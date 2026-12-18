## Context

SRM can now say what should be judged about a partner — `AssessmentCriterion` hangs the evaluation criteria off
each `PartnerType` — but nothing can record a judgement. This change adds the record, and only the record.

Two follow-ups are already scoped and depend on it: `add-partner-assessment-score` computes the per-criterion
and overall averages at read time, and `add-partner-rating-sort` denormalises the overall average onto
`Partner` so the partner list can be ordered by it. Several decisions below are made with those in view; each
says so.

Four things were settled before this design and are inputs, not open questions:

- **Ratings are a continuous stream, not rounds.** A user picks a criterion and scores it. There is no period,
  no "assessment" to open or close, and no completeness to satisfy.
- **The overall average is macro** — the mean of the per-criterion means, so each criterion weighs the same
  regardless of how often it was rated. A micro average (every rating over every rating) would reintroduce
  weighting by usage, which is the opposite of the deliberate decision to have no weights.
- **A criterion's average is over all its ratings**, not just the most recent. The number is a track record:
  robust with sparse data, and improvement has to be sustained to show.
- **`Partner.RiskLevel` and `DueDiligenceStatus` stay human-set.** The score is separate evidence shown
  alongside them, not an input to them.

Nothing in this change computes any of that. It exists so that the arithmetic has something correct to read.

## Goals / Non-Goals

**Goals:**

- Record one rating per act of judgement, with the evidence that justifies a negative one.
- Make a rating impossible to record against a criterion that does not apply to the rated partner.
- Keep the record trustworthy: append-only, retractable by its author, and never silently edited.
- Leave `Partner` untouched — no navigation collection, no column, no change to what a partner read loads.
- Put the surface behind partner permissions, so the person who assesses a partner is not required to hold
  catalogue-administration rights.

**Non-Goals:**

- Any average, per-criterion or overall. That is change #2.
- Any denormalised value on `Partner`, any recompute, and any sorting or filtering of the partner list by
  score. That is change #3.
- Rounds, periods, completeness percentages, or a "fully assessed" state.
- Feeding `RiskLevel` or `DueDiligenceStatus`.
- Attaching documents to a rating as evidence. The comment is the evidence for now; `Document` already has its
  own owner model and adding a sixth owner is its own change.

## Decisions

### Its own aggregate root, not a collection on `Partner`

`PartnerAssessmentRating` is `SoftDeletableEntity, IAggregateRoot` with `PartnerId` as a plain foreign-key
`Guid`. `Partner` gains nothing.

`PartnerByIdSpecification` already `Include`s four collections, and the `partner-aggregate-loading` spec exists
because getting that wrong shipped undetected for the life of the feature. Ratings are unbounded in a way those
four are not — a partner accumulates them forever — so making them a fifth collection would mean every
`GET /api/partners/{id}`, every status change, every approval and every MoU signature loads the entire rating
history to return a partner.

`sadaqa_erp` reached the same conclusion and wrote the reason on `PurchaseOrderNote`: *"Its own aggregate root
rather than a child collection of PurchaseOrder: the lifecycle commands care only about status and must not
drag every note into memory to flip one field."*

The cost is that change #3's denormalised column cannot be maintained by an in-memory recompute inside one
aggregate the way `ProcurementRequest.RecomputeEstimatedCost` does. It will instead be a domain-event handler
staging its write on the same `DbContext`, committing atomically through `TransactionBehavior` — which is how
all nine of SRM's existing handlers work, and which cannot go stale.

### Append-only with retraction, not update

There is no `Update` method and no `PUT`. The absence is the rule, not an omission.

An average over a mutable history is not reproducible: the same question asked twice can give different answers
with nothing recording why. Append-only plus retraction keeps every input to the future arithmetic either
present and true, or explicitly withdrawn with an actor and a timestamp against it.

Retraction is a soft delete. `SoftDeleteInterceptor` turns `Remove()` into an update and
`SoftDeleteQueryFilterConvention` hides the row, which means **the score calculation in change #2 never has to
know retraction exists** — a retracted rating simply is not in the result set. That is the main reason to
prefer soft delete over a `Voided` flag the arithmetic would have to remember to filter.

`Note` is the precedent and the first `SoftDeletableEntity` in SRM; `PurchaseOrderNote` states the same
append-only rule in `sadaqa_erp`. The one improvement over the latter is retaining the row: `sadaqa_erp` hard
deletes its notes.

The load goes through a `GetVisibleByIdAsync`-style lookup rather than the inherited key lookup, so retracting
an already-retracted rating is a deterministic 404 instead of whatever the change tracker happens to hold —
`RetractNoteCommandHandler` records the same reasoning.

### Author is a domain field, distinct from the audit columns

`RatedByUserId` is a typed `Guid` on the aggregate, alongside the inherited `CreatedBy`.

They are not the same thing. `CreatedBy` is infrastructure attribution — a nullable string the audit
interceptor stamps. The author is a domain concept a rule compares against:
`currentUser.LocalUserId != rating.RatedByUserId` decides the 403 on retraction, and change #2's read surface
will want to show who gave a score. Both `Note.AuthorUserId` and `PurchaseOrderNote.AuthorId` make the same
split for the same reason.

The author never comes from the payload. It is resolved from the authenticated request, and it must name an
active user — `CreateNoteCommandHandler` explains why the second check earns its place: *"resolving is not the
same as being allowed — a caller whose local mirror exists but has since been deactivated can still be holding
a token that has not expired."*

### The criterion must belong to the rated partner's type, and be active

Two checks, both stateful, both in the handler rather than the validator: load the partner to learn its
`PartnerTypeId`, then confirm the criterion exists, is active, and carries that same `PartnerTypeId`.

Without the first check, an NGO could be scored on a Government Agency criterion, and change #2's per-criterion
average would group ratings under a criterion that does not apply — a number that looks valid and means
nothing. Without the second, retirement would be advisory: the whole point of retiring a criterion is that it
stops being asked.

Ratings recorded before a retirement are untouched. This is the rule already settled in the catalogue's design
and it is what keeps retirement free of fan-out: **a score reads only the ratings recorded, never the current
state of the catalogue.** Retiring a criterion therefore recomputes nothing, for any partner, ever.

*Alternative considered:* letting the criterion be any active criterion, and relying on the UI to offer only
the right ones. Rejected — a rule the API does not enforce is a rule the data will eventually violate, and the
violation is silent.

### Comment required at 1 and 2, optional from 3 up

The threshold sits where the scale stops being ambiguous: on 1–5, 3 is the neutral middle, so 1 and 2 are the
unambiguously negative values.

This mirrors what both codebases already do — a reason is demanded exactly where an action is negative
(`Project.PauseReason`, `Project.RejectionReason`, `Project.CancellationReason`, `RepairRequest.RejectionReason`,
`PurchaseOrder.CancellationReason`) and left optional on the happy path (`Partner.ApprovalReason`). A score of 2
with no evidence tells a partner manager that something is wrong and nothing about what.

*Alternatives considered:* always optional, which makes the low scores that most need explaining the easiest to
leave bare; and always required, which taxes the routine case of confirming that something is fine.

Being conditional makes it a cross-field validation rule (`When(x => x.Score <= LowScoreCommentThreshold)`),
which FluentValidation handles directly.

### The 1–5 bound is declared once

`MinRating` and `MaxRating` are constants on the aggregate. The factory guards against them and the validator
reads them, so a bad score is a 400 naming the field rather than a 500 from a thrown guard, and the two can
never disagree.

`stored-value-bounds` requires exactly this: *"the maximum SHALL be declared on the value object itself, and the
persistence mapping SHALL read that declaration rather than repeat the number."* `sadaqa_erp`'s
`SetSupplierRating` writes `0..5` twice as independent literals — in `InclusiveBetween(0, 5)` and in
`Guard.Against.OutOfRange(rating, ..., 0, 5)` — and its own comment acknowledges the duplication. That is the
thing being avoided, and it is the small version of the failure this whole feature has to avoid at scale: one
rule, one place.

*Alternative considered:* a `Rating` value object. Rejected as a type with no behaviour — the bound is the whole
of it, and the average change #2 computes is a decimal, not a rating, so the type would not be reused there.
A constant pair is the same guarantee with less ceremony, and matches how every catalogue declares
`MaxNameLength`.

### Repeated ratings are the feature, so nothing is unique

No unique index on `(PartnerId, AssessmentCriterionId)`, no minimum interval, no "one per day". The whole point
is that a partner is rated on communication in January and again in March.

The non-unique index on that pair exists purely to serve the reads: listing one partner's ratings, and change
#2's `GROUP BY AssessmentCriterionId`.

### Routes: nested for the partner-scoped operations, flat for retraction

```
POST   /api/partners/{partnerId}/assessment-ratings     srm:partners.manage
GET    /api/partners/{partnerId}/assessment-ratings     srm:partners.read
                                                        ?criterionId=&pageNumber=&pageSize=
DELETE /api/assessment-ratings/{id}                     srm:partners.manage
```

The prefix is `/api/`, not `/api/srm/`: only the catalogue routes carry the module segment, and partners,
contacts, notes and tasks all sit directly under `/api/`.

**The list is paged.** A partner's ratings grow without bound, which is the same reason `Notes`, `Partners`,
`Tasks` and `Documents` are paged and the assessment-criteria catalogue is not. It returns
`PaginationResult<T>` and its query carries a validator, as `paged-query-bounds` requires. Change #2's
per-criterion averages are computed by a database aggregate over the whole set, not by reading this list, so
paging here does not constrain the arithmetic.

Recording and listing are meaningless without a partner, so it is in the path — the same reasoning that put the
partner type in the assessment-criteria create route, and the same asymmetry: retraction is keyed by the
rating's globally unique id, and repeating the partner there would only allow the path and the record to
disagree. `Note` deletes flat by id for the same reason.

**Permissions are `srm:partners.*`, not `srm:catalogues.*`.** A rating is data about a partner. This is also the
fix for a problem recorded in the catalogue change's design: the criteria list sits behind
`srm:catalogues.read`, which is administrative, and an assessor may not hold it. Change #2's read surface will
return criteria together with their scores from under the partner routes, so the assessor never needs to call
the catalogue at all.

*Alternative considered:* a dedicated `srm:assessments.*` permission pair. It would need manifest registration
and would only pay off once the roles genuinely diverge. Reusing the partner permissions is the smaller step,
and splitting later is a contained change.

## Risks / Trade-offs

**A rating outlives the reason it made sense** → A partner changing type leaves ratings pointing at criteria of
the old type. Nothing here breaks, because a criterion is never deleted and the FK always resolves, but change
#2's per-criterion average would mix criteria from two types under one partner. Left open deliberately: it is
an arithmetic question, it belongs to the change that does arithmetic, and forcing an answer here would either
delete history or block a legitimate reclassification.

**The comment threshold is a product judgement encoded in a validator** → If 3 turns out to deserve evidence
too, or if 2 turns out not to, the change is one constant and one spec scenario. The threshold is named
(`LowScoreCommentThreshold`) rather than inlined so it is findable and so the spec and the code cannot drift.

**Soft delete hides ratings from the score but not from the database** → A retracted rating is invisible to
every read that respects the query filter. Any future report deliberately reading retracted rows must call
`IgnoreQueryFilters()`, and any such reader has to decide what a retracted rating means before counting it.
Recorded so the second soft-deletable aggregate does not repeat the reasoning from scratch.

**Two write paths will matter later, and only one exists now** → Change #3's denormalised column must be
recomputed on both recording *and* retraction. Retraction is a soft delete, which raises no domain event by
itself, so that change has to make the aggregate register events on both actions rather than assume the create
path is the only one. Flagged here because the omission would be invisible: the column would simply be wrong
after every correction.

## Migration Plan

One EF migration adds `PartnerAssessmentRatings`: `Id` (PK), `PartnerId` (FK to `Partners`, required,
restrict), `AssessmentCriterionId` (FK to `AssessmentCriteria`, required, restrict), `Score` (int, required),
`Comment` (nullable, max 2000), `RatedByUserId` (required), the audit columns, the soft-delete columns, and a
**non-unique** index on `(PartnerId, AssessmentCriterionId)`.

Restrict on both foreign keys: neither a partner nor a criterion should be removable out from under recorded
judgements, and neither is deletable through the API in the first place.

Purely additive. No existing table, column, contract or endpoint changes. Nothing to backfill — there is no
prior source of ratings. Rollback is dropping the table; nothing else reads it yet.

## Open Questions

None blocking. Two are deliberately deferred to the change that computes, listed so they are not mistaken for
oversights:

- **What a per-criterion average means for a partner whose type changed**, when the ratings span criteria of
  both types.
- **Whether the overall average is exposed as a bare number or also as a band** (a label such as
  *Excellent / Reliable / Mixed / Risky*). A mean of 3.4 is not self-explanatory to a reader, but a banding
  scheme is a product decision with no precedent in either codebase, and it changes nothing about how ratings
  are recorded.
