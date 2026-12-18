## 1. Domain reorg — feature-bucket (isolated commit; do first)

- [x] 1.1 Create `Domain/Partners/` with `Partner.cs` and `PartnerProfile.cs` at the slice root, and `Domain/Partners/ValueObjects/` holding `BankAccount.cs` (moved from `Domain/ValueObjects/`)
- [x] 1.2 Create `Domain/Partners/Enums/` and move all SRM SmartEnums (`PartnerType`, `PartnerStatus`, `DueDiligenceStatus`, `RiskLevel`, `ProgramArea`, `RedFlag`)
- [x] 1.3 Create `Domain/Partners/Events/` and move `PartnerCreatedDomainEvent.cs`; create `Domain/Partners/Specifications/` and move `PartnersListSpecification.cs`
- [x] 1.4 Update namespaces to follow folders (`Talim.Erp.Srm.Domain.Partners[.Enums|.Events|.Specifications]`); update `PartnerProfile` doc to state it is a non-persisted construction input, not an aggregate
- [x] 1.5 Fix all `using`/type references in Application (handlers, validators, `PartnerMappers`, DTOs) and Infrastructure (`PartnerConfiguration`, `SrmDbContext`, `PartnerRepository`, `IPartnerRepository`)
- [x] 1.6 Update test usings (`CreatePartnerCommandHandlerTests`, `PartnerQueryHandlerTests`, `PartnerMappersTests`) and the `typeof(Srm.Domain.Aggregates.Partner)` anchor in `ArchitectureRulesTests.cs` → `Domain.Partners.Partner`
- [x] 1.7 Regenerate `SrmDbContextModelSnapshot.cs` to match the new namespaces; leave historical `InitialCreate.Designer.cs` untouched
- [x] 1.8 Verify: solution builds, all tests pass (arch fitness functions included), and a throwaway `dotnet ef migrations add` produces an empty diff (do not commit the probe migration)

## 2. Document the convention

- [x] 2.1 Add the one-folder-per-aggregate convention to `backend/AGENTS.md` (`Domain/<Aggregate>/` with `Enums/`, `Events/`, `Specifications/` subfolders and folder-following namespaces), noting it is the layout the future Contact aggregate follows

## 3. Write-side mapper

- [x] 3.1 Add `PartnerMappers.ToProfile(CreatePartnerCommand) → PartnerProfile`, moving the `Resolve`/`ResolveList` SmartEnum resolution and value-object construction into the mapper
- [x] 3.2 Slim `CreatePartnerCommandHandler` to call `PartnerMappers.ToProfile(request)`; update the mapper's XML doc to drop the "write side built inline" note and describe the command→construction-input transform
- [x] 3.3 Verify: create-partner unit tests still pass (invalid VO/SmartEnum still yields `Result.Invalid` via `DomainExceptionBehavior`)

## 4. List read path — AsNoTracking

- [x] 4.1 Add `.AsNoTracking()` to the `Query` chain in `PartnersListSpecification` (via the `Ardalis.Specification` builder extension — no EF dependency in Domain)
- [x] 4.2 Verify: list query returns the same results and the arch `Domain_layer_has_no_infrastructure_dependencies` test still passes

## 5. Paging offset overflow guard

- [x] 5.1 Add a cross-field rule to `ListPartnersQueryValidator`: `(long)(PageNumber - 1) * PageSize <= int.MaxValue` with a clear message
- [x] 5.2 Add a unit test asserting an overflowing `pageNumber`/`pageSize` combination is rejected with a validation error (`400`), and a boundary case just under the limit passes
