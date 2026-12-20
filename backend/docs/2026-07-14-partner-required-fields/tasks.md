## 1. Domain (required core + birth status)

- [x] 1.1 `PartnerProfile`: make `PartnerType`, `Email`, `Phone`, `Address` non-nullable (`= null!`)
- [x] 1.2 `Partner`: `= null!;` initializers on the four properties; constructor takes a non-null `PartnerType` and a `PartnerStatus`
- [x] 1.3 `Partner.Create(name, nowUtc, profile, PartnerStatus? initialStatus = null)` — `Guard.Against.Null` on the four required profile fields; status defaults to `Draft`, guarded ∈ `{Draft, Active}`
- [x] 1.4 `Partner.Update` — guards the same four required fields (can no longer be cleared)
- [x] 1.5 Domain tests: required-core enforced, default Draft, Active accepted, Suspended/Archived birth rejected; shared `PartnerTestData.ValidProfile()` helper; existing tests migrated (48 pass)

## 2. Application (command, mapper, validators)

- [x] 2.1 `CreatePartnerCommand` gains `string? Status`; handler resolves it and passes to `Create`
- [x] 2.2 `PartnerMappers.ToProfile` — resolves the four required fields unconditionally (no null branches); `ToDto` drops redundant `?.`
- [x] 2.3 `CreatePartnerCommandValidator` — `PartnerType`/`Email`/`Phone` required, full `address` required, `Status` ∈ `{Draft, Active}`, `RecommendationSummary` ≤2000
- [x] 2.4 `UpdatePartnerCommandValidator` — same required core + `RecommendationSummary` ≤2000
- [x] 2.5 Application tests: create-with-status, missing-core rejected, non-birth status rejected, only-required passes; handler/validator/query tests migrated to `ValidProfile()`/`ValidCreateCommand()` (34 pass)

## 3. Contracts & API

- [x] 3.1 `CreatePartnerRequest` gains optional `Status`; `CreatePartnerEndpoint` passes it through
- [x] 3.2 `backend/docs/API.md` #2 — required core, `status` field, new minimal body, corrected full example

## 4. Persistence & Migration reset

- [x] 4.1 `PartnerConfiguration` — `Email`/`Phone`/`PartnerType` `.IsRequired()`, `Address` owned navigation required, `RecommendationSummary`/`ApprovalReason` `HasMaxLength(2000/1000)` (dropped `text`)
- [x] 4.2 Deleted `InitialCreate` + `AddPartnerGovernance` + snapshot; regenerated a single `20260714023004_InitialCreate` (required columns `nullable: false` + `varchar`, governance columns folded in) in the original migrations folder
- [ ] 4.3 Drop + recreate the dev SRM database — NOT run here (no live Postgres in this environment). Run `dotnet ef database drop -f` then `database update` (or let the host migrate on boot) against the dev DB.

## 5. Verification

- [x] 5.1 Srm + ApiGateway host build clean (0 CS8618/CS8601, string-length warnings gone); domain (48) + application (34) + architecture (15) tests pass
- [x] 5.2 Integration tests migrated to `ValidProfile()` and compile clean (run under Docker/testcontainers; not executed here — no Docker)
- [ ] 5.3 Verify end-to-end against the running API — NOT run here (needs the Aspire stack live): create with defaults (→ Draft), `status=Active` (→ Active), reject `status=Suspended` (400), reject a body missing `email` (400)
