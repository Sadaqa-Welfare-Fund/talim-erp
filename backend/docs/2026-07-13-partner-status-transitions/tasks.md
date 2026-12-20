## 1. Domain

- [x] 1.1 In `Partner` (Domain/Aggregates), add guarded `Activate()`, `Suspend()`, `Archive()`, `Restore()` — each checks the current `Status` against the legal transition table and rejects an illegal one (domain/validation error), then sets the new `Status`

## 2. Application

- [x] 2.1 Add `ChangePartnerStatusCommand(Guid Id, string Status)` and its handler — load the partner (`NotFound` → 404), resolve the target via `SmartEnum<PartnerStatus>.TryFromName` (unknown → `Result.Invalid`), invoke the matching transition (illegal → `Result.Invalid`), save, return the updated partner
- [x] 2.2 Validate the status name in the command validator (non-empty + valid `PartnerStatus`), matching the create validator's catalogue-membership style

## 3. API

- [x] 3.1 Add `PartnerApiRoutes.ChangeStatus = $"{Base}/{{id}}/status"`
- [x] 3.2 Add `ChangePartnerStatusEndpoint` — `Put(PartnerApiRoutes.ChangeStatus)`, `Policies(PermissionPolicy.For(SrmPermissions.Partners.Manage))`, request `{ status }`, returns `Results<Ok<PartnerResponse>, ValidationProblem, ProblemHttpResult>` mirroring `CreatePartnerEndpoint`

## 4. Verification

- [x] 4.1 Backend builds — `dotnet build` clean
- [x] 4.2 Unit tests for the transition guards (legal transitions succeed; illegal ones are rejected) mirroring the existing SRM handler/validator test style
- [x] 4.3 Exercise `PUT /api/partners/{id}/status` for a legal transition (Draft → Active), an illegal one (Suspend a Draft), and an unknown status; confirm 200 / 400 / 400 respectively (pending user)
