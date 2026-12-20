## Why

A partner is classified by exactly one PartnerType, but there is no way to record *what should be
evaluated* about a partner of that type. The evaluation dimensions are not universal — an NGO is judged on
things a Government Agency is not — so a single generic question set cannot work. This change introduces the
per-type instrument: a catalogue of assessment criteria owned by a PartnerType, so that a later change can
record a 1–5 rating per criterion for a given partner and compute an overall partner rating.

It lands first because the rating work has nothing to point at until the criteria exist.

## What Changes

- New `AssessmentCriterion` catalogue aggregate: `PartnerTypeId` (required, immutable), `Name`, `IsActive`.
- Uniqueness is **scoped to the parent type** — `(PartnerTypeId, Name)` — not global as in the other
  catalogues. "Communication" may exist independently for NGO and for Government Agency.
- Bulk create is nested under its parent so a criterion cannot exist without a type:
  `POST /api/srm/catalogues/partner-types/{partnerTypeId}/assessment-criteria`.
- Read and update are flat, keyed by the criterion's own id:
  `GET /api/srm/catalogues/assessment-criteria?partnerTypeId=&activeOnly=`,
  `GET /api/srm/catalogues/assessment-criteria/{id}`,
  `PUT /api/srm/catalogues/assessment-criteria/{id}`.
- The list returns criteria across every partner type when unfiltered, so an admin screen can group them by
  `PartnerTypeId` client-side; `partnerTypeId` narrows it to a single type.
- Retire only — a criterion is deactivated via `IsActive`, never deleted, so a rating recorded against it
  always resolves.
- Reuses the existing `srm:catalogues.manage` / `srm:catalogues.read` permissions. No new permission.
- `assessmentCriterion` is deliberately **not** added to the aggregated catalogue directory
  (`GET /api/srm/catalogues`): that surface is a flat `{ id, name }` picker feed with no room for the
  parent-type scope, and criteria are never chosen from a dropdown.

Not in scope, and deliberately deferred to the follow-up rating change: recording a rating per criterion for
a partner, computing a partner-level score, deciding whether retired or unanswered criteria count toward the
denominator, and the admin UI itself (a separate frontend change).

## Capabilities

### New Capabilities

- `assessment-criterion-catalogue`: creating (in bulk, under a partner type), updating, retiring,
  reactivating, getting, and listing assessment criteria; the parent-scoped uniqueness rule; the immutability
  of the parent link; and the criteria list's filtering and ordering.

### Modified Capabilities

None. `partner-type-catalogue` gains a dependent but none of its own requirements change: partner types are
still created, updated, retired and listed exactly as specified, and the catalogue directory keeps sourcing
`partnerType` from the same table. The new catalogue's dependency on it is stated in the new capability.

## Impact

**New code** — `Talim.Erp.Srm`, mirroring the `PartnerTypes` slice:

- `Domain/Catalogues/AssessmentCriteria/` — aggregate plus list / by-id / by-name specifications.
- `Application/Contracts/Persistence/IAssessmentCriterionRepository.cs` and its EF implementation.
- `Application/Features/Catalogues/AssessmentCriteria/` — bulk create, update, get, list, plus validators
  and mappers.
- `Api/Endpoints/Catalogues/AssessmentCriteria/` — four endpoints.
- `Talim.Erp.ApiContracts` — `AssessmentCriterionRequests.cs`, `AssessmentCriterionResponse`, and the route
  constants.

**Schema** — one migration adding the `AssessmentCriteria` table with an FK to `PartnerTypes` and a unique
index on `(PartnerTypeId, Name)`.

**Existing code** — read-only reuse of `IPartnerTypeRepository.ExistsAsync` to validate the parent on create.
Nothing existing is modified; no endpoint, contract, or table changes shape.

**Deviations from the eleven existing catalogues**, both deliberate and both documented in design.md: the
create route is nested under its parent, and uniqueness is composite rather than on `Name` alone.
