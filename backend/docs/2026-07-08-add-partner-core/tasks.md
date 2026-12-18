## 1. Module scaffolding

- [x] 1.1 Remove `Class1.cs` and create the `Api/`, `Application/`, `Domain/`, `Infrastructure/` folders in `Services/Talim.Erp.Partner`
- [x] 1.2 Adjust the `.csproj` (TargetFramework net10.0, ProjectReferences: SharedKernel, Identity.Abstractions, ApiContracts) mirroring the existing modules' pattern
- [x] 1.3 Add the project to `Talim.Erp.slnx` under the `/Services/` folder
- [x] 1.4 Add `partnerdb` in `AppHost.cs` and reference it on the `apigateway`
- [x] 1.5 Add the module's `ProjectReference` to `Talim.Erp.ApiGateway.csproj`

## 2. Domain

- [x] 2.1 Create the SmartEnums: `PartnerType`, `PartnerStatus`, `RiskLevel`, `DueDiligenceStatus`, `ProgramArea`, `RedFlag`, `Country` (ISO 3166), `Language` (ISO 639) — minimal value set
- [x] 2.2 Create the `BankAccount` value object (accountNo, accountName, bankName, branch, address, swift, iban, currency, isOfficial) with `Create()` + validation
- [x] 2.3 Create the `Partner : AuditableEntity, IAggregateRoot` aggregate — private ctor + `Create()`, properties with private setters (VOs Email/Phone/Address, enums, assessment fields, multi-value lists, `_bankAccounts`, `PrimaryContactId`)
- [x] 2.4 Implement the behavioural methods: `ApproveForNewProjects()`, `SetRiskLevel()`, `SignMou()`, `SetDueDiligenceStatus()`, `AddBankAccount()` with the "one official account" invariant, `SetPrimaryContact()`
- [x] 2.5 Register the relevant domain events (`PartnerCreatedDomainEvent` + handler) and `MediatorConfiguration`

## 3. Application (CQRS)

- [x] 3.1 Create the DTOs (`PartnerDto`, `PartnerListItemDto`, `AddressDto`, `BankAccountDto`) + `PartnerMapper`. Transaction marker = `ITransactional` (sadaqa's actual pattern; no `IPartnerCommand`)
- [x] 3.2 `CreatePartner`: Command + Handler + Validator (name required; email/phone valid when present; multi-value values within the catalogue)
- [x] 3.3 `GetPartner`: Query + Handler (returns `Result<PartnerDto>`, `NotFound` when missing)
- [x] 3.4 `ListPartners`: Query + Handler + Validator, with two Specifications (paged + filter-only for count), text search and status filter
- [x] 3.5 Create the Specifications in `Domain/Specifications` (`PartnersListSpecification`, `PartnersListFilterSpecification`; get by id uses `GetByIdAsync` from the base repo)
- [x] 3.6 Define the contract interfaces (`Application/Contracts/Persistence/IPartnerRepository`)

## 4. Infrastructure

- [x] 4.1 Create `PartnerDbContext` (`: DbContext, IModuleDbContext`, Wolverine/outbox integration) + `PartnerDbContextFactory` (design-time)
- [x] 4.2 Create `PartnerConfiguration` (EF): `OwnsOne(Address)`, VOs Email/Phone, enums via `HasConversion`, multi-value lists in `jsonb`, `_bankAccounts` in `jsonb`, indexes (Status, Name)
- [x] 4.3 Create `PartnerRepository : EfRepository<PartnerDbContext, Partner>, IPartnerRepository`
- [x] 4.4 Create `PartnerModuleExtensions` (`AddPartnerModuleServices` + `EnsurePartnerModuleDatabaseAsync`) — DbContext, repository, health check, validators, manifest (transaction = global `ITransactional`)
- [x] 4.5 Generate the initial `partnerdb` migration (`InitialCreate`)

## 5. Api + Authz

- [x] 5.1 Create routes, requests and responses in `Talim.Erp.ApiContracts/Partner` (+ `PartnerResponseMapper` in the Api layer)
- [x] 5.2 `CreatePartnerEndpoint` (`POST /api/partners`) → `Policies(PermissionPolicy.For(PartnerPermissions.Manage))`, returns 201 + Location
- [x] 5.3 `GetPartnerEndpoint` (`GET /api/partners/{id}`) → `PartnerPermissions.Read`, 200/404
- [x] 5.4 `ListPartnersEndpoint` (`GET /api/partners`) → `PartnerPermissions.Read`, paged result
- [x] 5.5 Register the `partner:partners.*` keys in the manifest (`PartnerPermissionManifest` + `PartnerPermissions` constants)
- [x] 5.6 Wire the module into the gateway (`AddPartnerModuleServices`, FastEndpoints assembly, enroll ancillary outbox, `EnsurePartnerModuleDatabaseAsync`)

## 6. Tests

- [x] 6.1 Domain tests (17): `Partner.Create` factory, "one official account" invariant, assessment, `BankAccount`
- [x] 6.2 Application tests (9): Create/Get/List handlers (validation, NotFound, paging/filter, invariant on the DTO)
- [x] 6.3 Integration test (Testcontainers Postgres): `PartnerDbContext` round-trip — jsonb, VOs, enums, address, invariant
- [x] 6.4 Architecture Tests recognise Partner (Domain with no infra + valid manifest keys) — 15 green

## 7. Verification

- [x] 7.1 `dotnet build` of the solution with no errors
- [ ] 7.2 e2e HTTP via AppHost (Create→Get→List with a Keycloak token) — NOT automated (needs the stack + a token); persistence covered by 6.3
- [x] 7.3 `openspec validate add-partner-core` with no errors

## 8. Post-implementation (see design.md → Addendum)

- [x] 8.1 Mediator fix: centralise `AddMediator()` + `Mediator.SourceGenerator` on the gateway; remove from the 3 modules (pre-existing cross-module routing bug). Validated at runtime.
- [x] 8.2 Rename module `Talim.Erp.Partner` → `Talim.Erp.Srm` (module-level: DbContext, ModuleExtensions, Manifest, `srmdb`, ApiContracts, 3 test projects). `Partner` kept at the aggregate level.
- [x] 8.3 Permission keys → `srm.access` / `srm:partners.read` / `srm:partners.manage` (ModuleKey `srm`).
- [x] 8.4 Rebuild + 42 green tests (17 domain + 9 application + 1 Postgres integration + 15 architecture).
