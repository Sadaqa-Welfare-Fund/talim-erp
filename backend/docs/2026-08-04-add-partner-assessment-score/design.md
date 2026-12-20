## Context

Ratings exist and nothing reads them as a number. This change adds the arithmetic and one endpoint, and writes
no schema at all.

Four decisions were settled before this design and are inputs rather than open questions: the overall score is
a **macro** average (the mean of the per-criterion means); a criterion's average covers **all** its ratings
rather than the latest; the score is **computed on read**, with nothing denormalised; and `Partner.RiskLevel`
and `DueDiligenceStatus` stay human-set and are neither read nor written here.

Two things this change inherits and must not undo. First, the rule that makes the whole feature cheap: **the
score reads only recorded ratings, never the catalogue.** Retirement, addition and reclassification all become
free because no partner's number depends on the catalogue's current state. Second, retraction is a soft delete
behind a global query filter, so a retracted rating is gone before any aggregate sees it — the arithmetic
never mentions retraction, and should not.

The failure being designed against is specific and documented. The legacy carried a score column written with
`±1` at three call sites and `±5` at two more, which the engine that consumed it never read; it recomputed
its own number from a third formula, and a separate sweep job existed to repair the drift. One formula, in one
place, is the entire mitigation.

## Goals / Non-Goals

**Goals:**

- Compute the per-criterion and overall numbers in one place, such that the breakdown and the total cannot
  disagree.
- Serve the assessor's whole screen from one call, behind partner permissions, so the catalogue endpoint —
  which is administrative — is never needed to rate a partner.
- Keep the arithmetic independent of the catalogue's current state, so no catalogue edit triggers a write
  anywhere.
- Add no schema.

**Non-Goals:**

- Any denormalised value on `Partner`, any recompute, any sorting or filtering of the partner list by score.
  That is `add-partner-rating-sort`.
- Banding the number into a label.
- Trend over time. The data supports it — every rating carries its timestamp — but a series endpoint is its own
  change with its own questions about bucketing.
- Weighting, whether by criterion or by recency.
- Module-wide statistics. This is one partner's read, not a `statistics-api` sibling.

## Decisions

### The overall score is computed in the handler from the per-criterion averages

Not by a second database aggregate, and not by a nested `AVG(AVG(...))` in SQL.

The response already carries every per-criterion average. Deriving the total from that same in-memory list
makes it arithmetically impossible for the two to disagree — which is precisely the class of defect that cost
the legacy a score column nobody trusted. A second query computing the same number a second way would be
correct on the day it was written and would drift the first time either changed.

It is also cheap: a partner has tens of criteria, not thousands. The expensive part — grouping the ratings — is
already done server-side.

*Alternative considered:* computing the macro average in SQL with a nested aggregate. It would return one
number in one round trip, but the breakdown still has to come back for the response, so the query is not saved,
only duplicated.

### The repository returns raw per-criterion aggregates, with none of the response's decisions applied

```csharp
public sealed record CriterionRatingAggregate(Guid AssessmentCriterionId, decimal AverageScore, int RatingCount);
```

One method, `GetCriterionAveragesAsync(partnerId, ct)`, grouping by criterion server-side. It returns only
criteria that have live ratings — the query cannot know about criteria with none, and should not try.

This follows the `*StatisticCounts` precedent exactly: raw numbers keyed by the value they belong to, no
seeded members, no ordering, no names. Every decision the response makes — the union with active criteria, the
ratable flag, the ordering, the rounding — is the handler's, where it can be read in one place and tested
without a database.

The global soft-delete filter applies because this is a plain LINQ aggregate over the `DbSet`, which is the
whole reason retraction needs no mention anywhere in this change.

### The breakdown is a union, not a filter

The response lists the active criteria of the partner's current type **plus** every criterion carrying live
ratings for this partner. Three cases fall out, and all three are needed:

```
active, rated       → average + count, ratable        the normal case
active, unrated     → no average, count 0, ratable    what is left to rate
rated, not active   → average + count, NOT ratable    retired, or the partner's former type
    (or of another type)
```

Without the union the endpoint serves the score but not the form, and the assessor is sent back to the
catalogue — behind `srm:catalogues.read`, which is administrative and which they may not hold. That permission
mismatch was recorded as a risk when the catalogue shipped, and closing it here is half the point of the change.

Note what the union does **not** do: an unrated criterion appears in the list but contributes nothing to the
arithmetic. Listing and counting are separate concerns, and conflating them would make the score depend on the
catalogue after all — adding a criterion would silently lower every partner of that type.

### `IsRatable` restates the create handler's rule, deliberately

`isRatable` is true exactly when the criterion is active **and** belongs to the partner's current partner type
— the same two conditions `CreatePartnerAssessmentRatingCommandHandler` enforces before accepting a rating.

The duplication is intentional and worth naming: if the two ever disagree, the UI offers a control the API
refuses, or hides one it would accept. A test asserts the agreement rather than trusting it.

*Alternative considered:* exposing `isActive` and `belongsToCurrentType` as two flags and letting the client
combine them. Rejected — it publishes the rule's internals and invites a client to recombine them differently.

### A partner that changed type keeps its old ratings in its score

They are historical fact, and excluding them would mean the score consults the catalogue to decide what counts
— the exact dependency that keeps retirement free of fan-out.

The consequence is real and is made visible rather than hidden: after a reclassification the score mixes
criteria from two types, and every criterion from the former type comes back marked not ratable, so a reader
can see the mixture. Whether the product wants a reclassification to reset the score is a question this change
does not answer; if it ever does, it is a deliberate write, not a silent recomputation.

### A bare number, not a band

No `Excellent / Reliable / Mixed / Risky` label. Neither codebase has a banding scheme, the thresholds are a
product decision nobody has made, and inventing them here would put a judgement in the API that belongs in a
conversation. Adding a band later is additive and breaks nothing.

The mitigation for a bare number's opacity is already in the response: every average travels with the count it
rests on, so 4.5 from one rating reads differently from 4.5 from twenty.

### Rounded to two decimal places

The value exists to be displayed and compared. Postgres `AVG` over an integer column returns `numeric`, so the
input is exact and the rounding is a presentation decision made once, in the handler, rather than left to
each caller.

### Not a `statistics-api` sibling

`GET /api/partners/statistics` describes the whole module and takes no parameters. This describes one partner
and is addressed by id. It sits under the partner's own routes, follows the partner read permission, and
borrows the statistics family's repository shape without joining its capability.

## Risks / Trade-offs

**The score is recomputed on every read** → An aggregate over one partner's ratings, using the
`(PartnerId, AssessmentCriterionId)` index the previous change created. A partner accumulates tens to low
hundreds of ratings, so this is a small indexed group-by. If a partner list ever needs the number per row, that
is the denormalised column in `add-partner-rating-sort` — and the reason that change exists, rather than a
reason to store it here.

**`isRatable` duplicates a rule enforced elsewhere** → Mitigated by a test that drives the create handler with
a criterion the score read marked ratable and asserts it is accepted, and with one marked not ratable and
asserts it is refused. The duplication stays honest because something fails when it stops being true.

**A macro average over very few criteria is volatile** → With two criteria, one bad score moves the total by
half a point. This is inherent to unweighted means over small sets, not to this implementation, and the rating
count published beside each average is what lets a reader see it. Worth knowing before anyone reads a
two-criterion partner's total as precise.

**A partner reclassified mid-life carries a mixed score** → Described above, made visible by the ratable flag,
and deliberately not resolved by silent exclusion.

## Migration Plan

None. No migration, no column, no index, no backfill. The endpoint is additive and nothing else reads it.
Rollback is removing the endpoint.

## Open Questions

None blocking. Two are noted so they are not mistaken for oversights:

- **Whether a reclassified partner's score should be reset or archived.** Deliberately unanswered; it is a
  product decision, and any answer is a deliberate write rather than a change to this arithmetic.
- **Whether a trend over time is wanted.** Every rating carries its timestamp, so the data is there. The
  questions a series raises — bucketing, empty periods, whether the trend is of the average or of the ratings —
  are its own change.
