## 1. Domain

- [x] 1.1 Add `Partner.Update(PartnerProfile profile)` — full-replace of the editable profile (email, phone, website, address, partnerType, riskLevel, recommendationSummary, the seven jsonb lists) reusing the private `Replace<T>` helper
- [x] 1.2 In `Update`, rebuild bank accounts: clear `_bankAccounts` then re-add each via `AddBankAccount` so the "one official account" invariant re-runs
- [x] 1.3 Confirm `Update` does NOT touch `Status`, `DueDiligenceStatus`, `MouSigned`, `ApprovedForNewProjects`, `PrimaryContactId`
- [x] 1.4 Domain unit tests: full-replace applies values, omitted fields cleared, one-official-account invariant holds, lifecycle/governance fields untouched

## 2. Application (UpdatePartner feature)

- [x] 2.1 Extract `IPartnerProfileCommand` (the profile fields; excludes `Name` and `Id`); make `CreatePartnerCommand` implement it and re-type `PartnerMappers.ToProfile` to take `IPartnerProfileCommand` (no behavior change to create). Also introduced shared `PartnerBankAccountInput` (replacing `CreatePartnerBankAccountInput`)
- [x] 2.2 Add `UpdatePartnerCommand` (the profile fields + `Guid Id`, implementing `IPartnerProfileCommand`), `IRequest<Result<PartnerDto>>, ITransactional`
- [x] 2.3 Add `UpdatePartnerCommandValidator` — the create rules plus `Id NotEmpty`
- [x] 2.4 Add `UpdatePartnerCommandHandler` — `GetByIdAsync` → `NotFound` when absent → `PartnerMappers.ToProfile(command)` → `Rename(command.Name)` → `Update(profile)` → `UpdateAsync` → `PartnerMappers.ToDto` (resolution stays in the mapper, handler thin)
- [x] 2.5 Application unit tests: not-found path, success maps to DTO, status unchanged

## 3. Contracts & API

- [x] 3.1 Add `PartnerApiRoutes.Update = $"{Base}/{{id}}"`
- [x] 3.2 Add `UpdatePartnerRequest` in `Talim.Erp.ApiContracts.Srm.Requests` (mirror `CreatePartnerRequest`; no `id` in body)
- [x] 3.3 Add `UpdatePartnerEndpoint` — `Put(PartnerApiRoutes.Update)`, `Policies(PermissionPolicy.For(SrmPermissions.Manage))`, `Route<Guid>("id")`, build command, switch on `result.Status` → `Ok<PartnerResponse>` / `ToValidationProblem` / `ToProblem`

## 4. Integration & Verification

- [x] 4.1 Infrastructure integration test (persistence harness): `Update` round-trip replaces jsonb lists / bank accounts, clears omitted fields, leaves status untouched. (HTTP 403/404/400 covered by the handler NotFound test, validator tests and the declarative endpoint policy — the Srm integration harness is DbContext-level, there is no WebApplicationFactory host for it.)
- [x] 4.2 Architecture-fitness tests (15) + unit tests (domain 37, application 22) pass; Srm project, integration project and ApiGateway host build clean. No migration: `Update` mutates existing columns only — no new persisted property on the aggregate.
- [ ] 4.3 Verify `PUT /api/partners/{id}` end-to-end against the running API — NOT run here: requires the Aspire stack (Postgres + Keycloak auth) live. Left for you to drive (`! ` run the AppHost, then a real PUT).
