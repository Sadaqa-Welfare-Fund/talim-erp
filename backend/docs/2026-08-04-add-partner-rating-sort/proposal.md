## Why

`add-partner-assessment-score` computes a partner's score on read, from that partner's ratings. That answers
"how is this partner doing" and cannot answer "show me the worst partners first" — the number exists only
inside a single-partner query, so the partner list has nothing to order by.

This is the third and last of the three, and the only one that denormalises anything. It exists for exactly one
reason: **ordering a list needs the value in a column.** If sorting were not wanted, nothing here would be.

## What Changes

- `Partner` gains `AssessmentScore` (`decimal?`) — the same macro average `GET /assessment-score` returns,
  stored so the list can order by it. `null` means the partner has no ratings, never that it scored zero.
- The column is recomputed **inside the same transaction as the write that changed it**, through domain events
  drained by `TransactionBehavior` after the write is flushed. The column and the ratings commit together or
  neither does, so the value cannot go stale.
- **Both write paths recompute.** Recording a rating and retracting one both move the number. Retraction is a
  soft delete performed by an interceptor, so the aggregate raises no event by itself — the retract command
  asks it to, explicitly.
- **The fold is extracted, not duplicated.** The arithmetic that turns per-criterion aggregates into one score
  moves out of `GetPartnerAssessmentScoreQueryHandler` into a single pure function that both the read and the
  recompute call. Two implementations of one formula is the defect this whole feature is designed against, and
  it would be introduced here or nowhere.
- The partner list gains `sortBy` and `sortDirection`, allow-listed, defaulting to today's order (name
  ascending). `sortBy=assessmentScore` orders by the column.
- **Unrated partners sort last in both directions.** Postgres places nulls last on `ASC` and first on `DESC`;
  a descending "best first" list would otherwise open with every partner nobody has rated.
- Every sort arm ends on `Id`, as `paged-query-ordering` requires — a page boundary falling between two rows
  with the same score must not repeat one and drop another.

**Decisions taken here, stated so they can be overridden rather than discovered:**

- **The column is named `AssessmentScore`, not `Rating`.** `Rating` would sit beside `RiskLevel` reading like a
  sibling judgement a human sets, and beside `PartnerAssessmentRating` reading like one of them. It is neither:
  it is the derived total.
- **The migration backfills.** A nullable column added to a table whose ratings already exist would otherwise
  report `null` — indistinguishable from unrated — until each partner's next rating. The backfill is SQL, which
  is a second expression of the formula; it is pinned by a test asserting it agrees with the C# fold rather
  than trusted to stay in step.
- **No sweeper job, and none is needed.** The legacy recomputed by an explicitly-called sync and kept a
  batch script to repair the drift it caused. The transaction is what removes the drift; a repair job would be
  a second source of truth for the same number.
- **No sorting by criterion.** `sortBy` offers `name` and `assessmentScore`. Ordering by a single criterion's
  average would need a per-criterion column or a correlated subquery, and nobody has asked for it.

## Capabilities

### New Capabilities

- `partner-score-projection`: the stored score, when it is recomputed, that it always equals what the read
  computes, and what it means when it is absent.

### Modified Capabilities

- `partner-list-filters`: gains sorting. Today the list is ordered by name with no way to change it; this adds
  an allow-listed `sortBy` and `sortDirection`, the null-placement rule, and the requirement that an unknown
  sort field degrades to the default rather than failing.

## Impact

**Schema** — one migration adding `Partners.AssessmentScore` (`numeric(3,2)`, nullable) and an index on it, plus
a one-time backfill statement.

**New code** — `Talim.Erp.Srm`:

- `Domain/PartnerAssessmentRatings/Events/` — recorded and retracted domain events, each with its handler.
  Mediator's generator fails the build on an event without one, so the pair is inseparable.
- A pure fold — per-criterion aggregates to one score — shared by the read handler and the recompute.
- `Partner.SetAssessmentScore`, and a method on `PartnerAssessmentRating` that raises the retraction event.

**Existing code** — `GetPartnerAssessmentScoreQueryHandler` is refactored to call the extracted fold rather
than compute inline. `CreatePartnerAssessmentRatingCommandHandler` and
`RetractPartnerAssessmentRatingCommandHandler` gain the event registration. `PartnersListSpecification` gains
the sort. `PartnerResponse` and the partners list response carry the score.

**A test is deliberately weakened, and narrowed to compensate.** `PartnerAssessmentRatingTests` asserts the
aggregate exposes no public instance method, which retraction now needs. It becomes an allow-list naming that
one method, so a future `UpdateScore` still fails it.

**Out of scope:** anything reading the column other than the list — the single-partner read keeps computing
from the ratings, so the two can be compared. Trend, banding, and weighting remain unbuilt.
