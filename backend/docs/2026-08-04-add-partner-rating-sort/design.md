## Context

The score is computed on read and lives nowhere. A single-partner query can produce it; a list of two hundred
partners cannot order by it without producing it two hundred times, which is not a query anyone should write.

So this change denormalises — the first derived value stored anywhere in SRM. A repository-wide search for
`Recompute` or `Recalculate` finds nothing today; every number in the module is a query-time aggregate, and
every child collection is a pure link table. That habit is being broken deliberately and for one reason:
`ORDER BY` needs a column.

The failure mode is well documented and comes from the same product's previous implementation. There, the
score was recomputed by a `syncPartnerData()` the caller had to remember to invoke, which caught its own
exceptions and returned `{ success: false }`; a separate batch script existed to repair the drift that
produced. The column and the data it described could disagree indefinitely and silently.

Two facts about this codebase make that failure avoidable rather than merely unlikely, and both were confirmed
before this design rather than assumed.

**`TransactionBehavior` drains domain events after the write is flushed and before the commit:**

```
handler stages    →  BeginTransaction  →  SaveChanges  →  drain domain events  →  SaveChanges  →  Commit
                                            ▲                    ▲
                                    rating row visible    recompute reads it
```

A recompute running inside a domain-event handler therefore queries a database that already contains the row
that triggered it, and its own write is flushed by the loop's second `SaveChanges` before the commit. There is
no window in which the two disagree, and no possibility of the recompute reading the pre-write state — which is
exactly what an inline recompute in the command handler *would* do, since repositories only stage.

**SRM's nine existing domain-event handlers all write on the same context and commit atomically**, unlike
`sadaqa_erp`'s, which load, defensively skip on a state mismatch, and log. The pattern this change needs
already exists here and does not exist there.

## Goals / Non-Goals

**Goals:**

- Order the partner list by score, which is the only reason to store it.
- Make staleness structurally impossible rather than unlikely: one transaction, both write paths, no job.
- Keep exactly one implementation of the formula, shared by the read and the projection.
- Leave the single-partner read computing from the ratings, so the two remain independently checkable.

**Non-Goals:**

- Filtering by score range. Sorting is what was asked for; a `scoreMin` filter is additive and unrequested,
  and no precedent for a numeric range filter exists in either codebase.
- Per-criterion columns, or sorting by one criterion's average.
- A repair job, a reconciliation report, or any second path that writes the column.
- Trend, banding, weighting. Still unbuilt, still out of scope.

## Decisions

### Domain events, not an inline call from the two handlers

The recompute runs in `INotificationHandler`s for a recorded event and a retracted event.

The alternative — a shared service both command handlers call directly — reads simpler and is wrong. A command
handler runs *before* `TransactionBehavior` flushes: `AddAsync` and `DeleteAsync` only stage, so a recompute
querying the database from inside the handler would aggregate the state as it was **before** the rating it was
triggered by. The result would be a column permanently one write behind, on both paths, with every test that
checks a single write passing.

The drain loop is what makes the event-handler placement correct, and it is the reason the mechanism is
worth the two extra files.

### Retraction has to ask for its event, because the interceptor will not

Recording raises its event from the factory, as any aggregate would. Retraction cannot: it is
`repository.DeleteAsync(rating)`, which stages a `Remove()` that `SoftDeleteInterceptor` rewrites into an
update. No domain code on the aggregate runs, so nothing registers an event.

The retract handler therefore calls `rating.Retract()` — which does nothing but register the event — and then
`DeleteAsync`. Two half-steps for one action, which is ugly, and the alternative is worse: an interceptor that
knows about this aggregate's events, or a column that silently stops updating on the correction path.

This is the omission the previous change flagged as invisible if missed: the column would be right after every
recording and wrong after every correction, and only a test that retracts would catch it. There is one.

**Consequence, stated because it weakens an existing test:** `PartnerAssessmentRatingTests` asserts the
aggregate exposes no public instance method at all. `Retract()` is one. The test becomes an allow-list naming
exactly that method, with the reason written beside it, so a future `UpdateScore` or `SetComment` still fails
it. The tripwire narrows rather than disappearing.

### One fold, extracted rather than duplicated

`GetPartnerAssessmentScoreQueryHandler` currently folds per-criterion aggregates into an overall score inline.
The recompute needs the same fold. Writing it twice would produce two formulas for one number — the precise
defect this feature was designed against, and the one the previous product paid for with a score column written
five different ways that the consumer never read.

So the fold moves into one pure function taking `IReadOnlyList<CriterionRatingAggregate>` and returning
`decimal?`: round each criterion's mean, average the rounded values, round again. Pure, so it is tested without
a database; shared, so the endpoint and the column cannot drift.

The read handler is refactored to call it. That is an edit to code shipped by the previous change, and it is
the right one — the alternative is the duplication.

### The column is `AssessmentScore`, nullable, and `null` never means zero

`decimal?`, `numeric(3,2)`, covering 1.00–5.00.

Named `AssessmentScore` rather than `Rating`: on `Partner` it would otherwise sit beside `RiskLevel` reading
like another judgement a human sets, and beside `PartnerAssessmentRating` reading like one of those rows. It is
neither — it is what they add up to.

`null` is "nobody has rated this partner". A zero would be a score somebody gave, and is not even in range.
Every read carries the nullability through rather than defaulting it, and the ordering rule below exists
because of it.

### Nulls last in both directions

Postgres orders nulls last on `ASC` and **first** on `DESC`. A descending "best partners first" list would
therefore open with every partner nobody has rated, which is the opposite of what the sort was asked for.

EF has no `NULLS LAST`, so the ordering leads with a boolean:

```csharp
Query.OrderBy(p => p.AssessmentScore == null)      // false (0) before true (1) — rated first, always
     .ThenByDescending(p => p.AssessmentScore)     // or ThenBy, per direction
     .ThenByDescending(p => p.Id);                 // paged-query-ordering
```

The leading key is direction-independent, so both directions put the unrated at the end.

### Sorting is allow-listed, defaults to today's order, and always ends on `Id`

```csharp
switch (sortBy?.ToLowerInvariant())
{
    case "name":            …
    case "assessmentscore": …
    default:                // today's order exactly: name ascending, plus the Id tie-break
}
```

An unrecognised field falls through to the default rather than erroring: a client-supplied string never reaches
a property lookup, and a renamed column degrades to "name A–Z" instead of a 500. `sadaqa_erp`'s
`SuppliersListSpec` is the pattern, comment for comment.

Every arm ends on `Id`. `PagedQueryOrderingTests` enforces it as a fitness function, and its docstring explains
what happens without it better than this design could: rows tied on the ordering value have no defined relative
order, so a page boundary between them returns one row twice and another never, and the missing row is
indistinguishable from one that does not exist.

### The migration backfills, and the backfill is pinned rather than trusted

A nullable column added to a table whose ratings already exist would read `null` for partners that have been
rated — indistinguishable from unrated — until each one's next rating happened to arrive.

The backfill is a SQL statement, which is unavoidably a second expression of the formula. Rather than pretend
otherwise, an integration test seeds ratings, runs the migration's backfill, and asserts the result equals the
C# fold for the same data. The promise is kept by proof rather than by claiming there is only one
implementation when there are visibly two.

*Alternative considered:* no backfill, and a one-off admin endpoint to populate. It moves the same SQL into
permanent surface area and leaves the column wrong until somebody remembers to call it.

### No sweeper, deliberately

The previous implementation had one, and needed it because its sync was neither transactional nor mandatory.
Here the transaction is the guarantee; a repair job would be a second thing that writes this column, and the
first time the two disagreed it would be unclear which was right.

If drift is ever suspected, the check already exists and costs nothing: read the partner's score two ways and
compare. That is a diagnostic, not a writer.

## Risks / Trade-offs

**The column is a cache, and a write outside the API bypasses it** → Anyone editing `PartnerAssessmentRatings`
directly in the database leaves `AssessmentScore` stale. Accepted: it is true of every denormalised value, no
API path can do it, and the single-partner read still computes from the ratings, so the discrepancy is
observable rather than hidden.

**Every rating write now costs an aggregate and an update** → One grouped query over one partner's ratings,
using the index the first change created, plus a single-row update — inside a transaction that was already
open. A partner has tens to low hundreds of ratings. If bulk rating import ever exists it should recompute once
at the end rather than per row, and this design does not offer that path.

**`Retract()` exists solely to raise an event** → It is a method that changes nothing, which reads oddly and
which a reviewer will question. Its docstring says why; the alternative was an interceptor with knowledge of
one aggregate's events.

**The read and the column could still diverge if the fold is bypassed** → The extraction is what prevents it,
and a test asserts the two agree after a recording, after a retraction, and for a partner rated on a retired
criterion. Nothing structurally forbids a future caller computing its own average; the test is the guard.

**A weakened test** → `Aggregate_ExposesNoMutator` becomes an allow-list. Narrower than before, and still
failing for anything that mutates the score or the comment, which was its purpose.

## Migration Plan

One migration:

1. Add `Partners.AssessmentScore` as `numeric(3,2)`, nullable.
2. Add an index on it — the list orders by it, and an unindexed sort over a paged list is a sort of the whole
   table per page.
3. Backfill from `PartnerAssessmentRatings`, excluding soft-deleted rows, grouping to per-criterion means and
   then averaging those, rounded to two decimals at both steps to match the C# fold exactly.

Additive: no existing column changes type or nullability, and no data is destroyed. Rollback drops the column;
the ratings are untouched and the read endpoint keeps working without it.

## Open Questions

None blocking. One is worth naming: **whether the score belongs on the partner list response at all, or only
in the sort.** It is returned because a list ordered by an invisible value is confusing, but that is a UI
judgement, and removing it from the payload later would be a breaking contract change rather than an additive
one — which is the reason to decide it now rather than later.
