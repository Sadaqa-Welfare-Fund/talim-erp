## Why

`add-partner-assessment-rating` records judgements; nothing reads them as a number. A partner can now be scored
4 on communication and 2 on distribution, and there is no way to ask how that partner is doing.

This change is the arithmetic — computed on read, stored nowhere. It also closes a permission gap opened by the
catalogue change: an assessor needs to see which criteria apply to a partner and what they have scored, and the
only surface offering criteria today sits behind `srm:catalogues.read`, which is administrative. This read
returns the criteria and their scores together, behind partner permissions, so the assessor never calls the
catalogue at all.

`add-partner-rating-sort` follows and is the only one of the three that denormalises anything.

## What Changes

- New read: `GET /api/partners/{partnerId}/assessment-score`, gated by `srm:partners.read`. It returns the
  partner's overall score, and per criterion the average, the number of ratings behind it, and whether the
  criterion can still be rated.
- **The overall score is a macro average** — the mean of the per-criterion means, so each criterion weighs the
  same however often it was rated. A micro average over every rating would weight a criterion by how much it
  has been used, which is the opposite of the deliberate decision to have no weights.
- **A criterion's average is over all of its live ratings**, not just the most recent. The number is a track
  record: robust when ratings are sparse, and improvement has to be sustained to show.
- **The score reads only recorded ratings, never the catalogue.** A criterion that has ratings counts toward
  the score whether or not it is still active, and a criterion with no ratings does not count as zero — it is
  absent from the arithmetic. Retiring a criterion therefore changes no partner's score, and no write fans out
  from the catalogue.
- Retracted ratings are excluded automatically: the global soft-delete filter removes them before any
  aggregate sees them, so the arithmetic never mentions retraction.
- The criteria list in the response is the union of *what has been rated* and *what can be rated now* — the
  active criteria of the partner's current type, plus any criterion carrying ratings for this partner. That is
  what lets one call drive both the score panel and the rating form.
- `IAssessmentCriterionRepository` gains a `ListByIdsAsync`, mirroring `IPartnerTypeRepository`'s, to resolve
  names for criteria that a partner-type filter would not reach — retired ones, and ones belonging to a type
  the partner has since left.

**Decisions taken here, stated so they can be overridden rather than discovered:**

- **The overall score is computed from the per-criterion averages already in the response**, in one place,
  rather than by a second database aggregate. The breakdown and the total are then incapable of disagreeing.
  This is the defect the legacy paid for — a score column written with `±1` at three call sites and `±5` at two
  more, which the engine that consumed it never read — and one formula in one place is the whole mitigation.
- **A bare number, no band.** No `Excellent / Reliable / Mixed / Risky` labelling. Neither this codebase nor
  `sadaqa_erp` has a banding scheme, the thresholds are a product decision nobody has made, and adding one
  later is additive. The average is returned alongside the count it rests on, so a caller can tell 4.5 from one
  rating apart from 4.5 from twenty.
- **Averages are rounded to two decimal places.** The value exists only to be displayed and compared; publishing
  full precision would show noise as signal.
- **A partner that changed type keeps its old type's ratings in its score.** They are historical fact, and the
  rule that the score never consults the catalogue is what makes retirement free of fan-out — reversing it here
  to exclude them would reintroduce exactly that. The response marks such criteria as not ratable, so the
  mixture is visible rather than silent.

## Capabilities

### New Capabilities

- `partner-assessment-score`: the per-criterion and overall arithmetic, what enters and leaves it, the shape of
  the read that serves both the score panel and the rating form, and the permission it sits behind.

### Modified Capabilities

None. `partner-assessment-rating` is read but unchanged — no new write, no change to what a rating is or how it
is recorded. `assessment-criterion-catalogue` gains a repository method, which is not a spec-level behaviour.

## Impact

**New code** — `Talim.Erp.Srm`:

- `Application/Contracts/Persistence/CriterionRatingAggregate.cs` — the raw per-criterion numbers as the
  database returns them, with none of the response's decisions applied, following the `*StatisticCounts`
  precedent.
- A `GetCriterionAveragesAsync` on `IPartnerAssessmentRatingRepository` and its EF implementation, grouping
  server-side.
- `ListByIdsAsync` on `IAssessmentCriterionRepository` and its implementation.
- `Application/Features/PartnerAssessmentRatings/Queries/GetPartnerAssessmentScore/` — query, handler, mapper.
- `Api/Endpoints/PartnerAssessmentRatings/GetPartnerAssessmentScoreEndpoint.cs`.
- `Talim.Erp.ApiContracts` — the response records and the route constant.

**Schema** — none. No migration, no column, no index. An aggregate over one partner's ratings uses the
`(PartnerId, AssessmentCriterionId)` index the previous change already created.

**Existing code** — read-only reuse of `IPartnerRepository` and `IAssessmentCriterionRepository`. The only edit
to an existing file is the new repository method on the criterion contract and its implementation.

**Out of scope:** the denormalised column on `Partner`, its recompute on both write paths, and sorting the
partner list by score — all `add-partner-rating-sort`. `Partner.RiskLevel` and `DueDiligenceStatus` stay
human-set and are not read or written here.
