## Why

`add-assessment-criterion-catalogue` gave every partner type its evaluation criteria, but nothing can be
recorded against them. A partner is classified, its type declares what should be judged, and there is still no
place to write down the judgement.

This change is the recording half only: one row per rating given, with the evidence that justifies it. No
average is computed here, nothing is denormalised onto `Partner`, and no list gains a sort. That was decided
when the Notes aggregate was split from judgement — *"Feedback and the rating engine are their own changes,
in that order"* — and it still holds. The two follow-ups (`add-partner-assessment-score`, then
`add-partner-rating-sort`) have nothing to read until the ratings exist.

## What Changes

- New `PartnerAssessmentRating` aggregate — a partner, one assessment criterion, a 1–5 rating, a comment, and
  the user who gave it. One row is **one rating**, not a completed assessment: there is no round, no period,
  and no notion of a partner being "fully assessed".
- **A partner may be rated on the same criterion any number of times.** Repeated ratings over time are the
  point, so there is deliberately no uniqueness constraint on `(PartnerId, AssessmentCriterionId)`.
- **Append-only, with retraction.** No update endpoint. Correcting a rating means retracting it and giving
  another — the rule `Note` and `sadaqa_erp`'s `PurchaseOrderNote` both state. Retraction is a soft delete, so
  the row survives, leaves every read, and stops counting toward any future average.
- **Only the author may retract.** Anybody else is refused with a 403 rather than a 404, matching
  `RetractNoteCommandHandler`: the caller can already see the rating in the list, so hiding its existence buys
  nothing.
- A rating SHALL only name a criterion that is **active** and belongs to **the rated partner's own partner
  type**. Rating an NGO on a Government Agency criterion is refused.
- Routes are nested where the partner is required and flat where the rating's own id is enough:
  `POST` and `GET /api/partners/{partnerId}/assessment-ratings`,
  `DELETE /api/assessment-ratings/{id}`. The list is paged, like every other unbounded list in the module — a
  partner's ratings grow without limit.
- Reads and writes are gated on `srm:partners.read` / `srm:partners.manage`. This is partner data, not
  catalogue administration — which also resolves the permission mismatch recorded in
  `add-assessment-criterion-catalogue`'s design, where an assessor would have needed `srm:catalogues.read`.
- The three stale XML comments in `Note.cs`, `Document.cs` and `DocumentType.cs` that point judgement at an
  aggregate named `Feedback` are corrected to name `PartnerAssessmentRating`.

**Decisions taken here, stated so they can be overridden rather than discovered:**

- **A comment is required when the rating is 1 or 2, and optional above.** On a 1–5 scale those are the
  unambiguously negative values, and the family requires a reason exactly where an action is negative
  (`Project.PauseReason`, `RejectionReason`, `CancellationReason`) while leaving it optional on the happy path
  (`Partner.ApprovalReason`). A score of 2 with no evidence is not actionable.
- **The 1–5 bound is declared once**, as `MinRating`/`MaxRating` constants on the aggregate, read by the
  validator rather than repeated as literals. `stored-value-bounds` requires the single declaration;
  `sadaqa_erp`'s `SetSupplierRating` writes its range twice and is the thing being avoided. A value object was
  considered and rejected: the bound carries no behaviour, and the average that change #2 computes is a
  decimal, not a rating.
- **The comment is bounded at 2000**, the width `Note.MaxBodyLength` and `PurchaseOrderNote.MaxBodyLength` both
  use, because it is the same kind of value — free prose a user types.
- **The author comes from the authenticated request, never the payload**, and must name an active user.
  Resolving is not the same as being allowed: a caller whose local mirror was deactivated can still hold an
  unexpired token. `CreateNoteCommandHandler` states the same rule.

## Capabilities

### New Capabilities

- `partner-assessment-rating`: recording a rating against one of the rated partner's own type's criteria, the
  evidence that accompanies it, the append-only/retract lifecycle and who may retract, the reference rules
  that a rating must satisfy, and listing a partner's ratings.

### Modified Capabilities

None. `partner-aggregate-loading` is deliberately untouched: `PartnerAssessmentRating` is its own aggregate
root holding `PartnerId` as a plain foreign key, so `Partner` gains no navigation collection and no partner
read loads any rating. `assessment-criterion-catalogue` is read but not changed.

## Impact

**New code** — `Talim.Erp.Srm`:

- `Domain/PartnerAssessmentRatings/` — the aggregate plus the specifications backing the list and the
  visible-by-id load.
- `Application/Contracts/Persistence/IPartnerAssessmentRatingRepository.cs` and its EF implementation.
- `Application/Features/PartnerAssessmentRatings/` — create, list and retract, with validators and mappers.
- `Api/Endpoints/PartnerAssessmentRatings/` — three endpoints.
- `Talim.Erp.ApiContracts` — request/response records and route constants.

**Schema** — one migration adding `PartnerAssessmentRatings`, with foreign keys to `Partners` and
`AssessmentCriteria`, the soft-delete columns, and an index on `(PartnerId, AssessmentCriterionId)` that is
**not** unique.

**Existing code** — read-only reuse of `IPartnerRepository`, `IAssessmentCriterionRepository` and
`IUserDirectory` for the reference checks. The only edits to existing files are the three XML comments naming
`Feedback`. No endpoint, contract or table changes shape.

**Second soft-deletable aggregate in SRM.** `Note` was the first; the interceptor, the query filter and the
`GetVisibleByIdAsync` pattern that makes retracting an already-retracted row a deterministic 404 all exist
already and are followed rather than reinvented.

**Out of scope, in order:** per-criterion and overall averages (`add-partner-assessment-score`); the
denormalised column on `Partner`, its transactional recompute on both write paths, and sorting the partner
list by it (`add-partner-rating-sort`). `Partner.RiskLevel` and `DueDiligenceStatus` stay human-set and are not
touched by any of the three.
