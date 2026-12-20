## Context

Sadaqa's first business module. The modelling decisions for the whole module were already validated and live in [`backend/docs/srm-module-design.md`](../../../backend/docs/srm-module-design.md) — this design covers only **slice 1: partner_org core** (Create + Get + List).

Current state: `Services/Talim.Erp.Srm/` exists as a scaffold (`csproj` + `Class1.cs`). Reference for patterns: the Assets/Supplier module in `../sadaqa_erp`. Constraints fixed by ADRs: modular monolith single-host (0001), co-located outbox (0002), CQRS+Mediator (0003), repository per aggregate (0004), local canonical UUID (0005), TimeProvider (0006), fitness tests (0007), in-app permission-based authz (0008).

## Goals / Non-Goals

**Goals:**
- `Talim.Erp.Srm` module compiling, wired into the gateway and the AppHost with its own `srmdb`.
- `Partner` aggregate with VOs, SmartEnums, assessment (loose fields), `BankAccount` jsonb child.
- Create + Get + List vertical slice end-to-end, with permission-based authz.
- Initial migration + tests (domain, application, integration) following the repo's pattern.

**Non-Goals:**
- contact, campaign, project, note/task (future slices).
- Keycloak User mirror and any field that references an internal user.
- Partner Update/Delete and state mutations beyond what Create needs.
- Defining the final values of each catalogue beyond the minimum needed for the slice to run.

## Decisions

Inherited from the module design (see doc) and applied to this slice:

- **`Partner` aggregate** : `Entity, IAggregateRoot`, private ctor + `Create()` factory, private setters, behavioural methods. Analogous to sadaqa's `Supplier`, but richer.
- **VOs** : `Email → EmailAddress`, `Phone → PhoneNumber`, `Address` (OwnsOne), all already in `SharedKernel`. Website = string. *Rejected alternative:* raw string with validation only in the Command — loses the domain guarantee.
- **Enums** : `SmartEnum<T>` for `PartnerType`, `PartnerStatus`, `RiskLevel`, `DueDiligenceStatus`, persisted by `name` via `HasConversion`. *Rejected alternative:* raw C# enum — does not follow the repo's pattern.
- **Multi-value** (`Countries`, `Languages`, `ProgramAreas`, `RecommendedFor`/`CautionFor`/`AvoidFor`, `RedFlags`) : SmartEnum lists in a `jsonb` column via a backing field (Asset's `_pictures` pattern). `Countries`=ISO 3166, `Languages`=ISO 639. `RecommendedFor`/`CautionFor`/`AvoidFor` = `List<ProgramArea>` (same catalogue). *Rejected alternative:* child table/Postgres array — overkill for the slice; jsonb suffices.
- **Assessment** : loose fields on the aggregate + methods (`ApproveForNewProjects()`, `FlagRisk()`, `SignMou()`), not a grouped VO. Independent evolution.
- **BankAccount** : child encapsulated in `jsonb` (backing field `_bankAccounts`), "one official" invariant enforced in the application (not in the DB). *Rejected alternative:* owned table (OwnsMany) — more robust but overkill for the initial slice.
- **CQRS** : Command (`CreatePartner`) + Queries (`GetPartner`, `ListPartners`) via Mediator; `Result<T>` (Ardalis) translated to HTTP in the endpoint; `ListPartners` uses two Specifications (paged + filter-only for count), the `ListAssets` pattern.
- **Authz** : `Policies(PermissionPolicy.For("srm:partners.manage"))` on writes, `"srm:partners.read"` on reads. Keys registered in the module's permission manifest (`IModulePermissionManifest`). ADR-0008.
- **Persistence** : own `SrmDbContext`, `srmdb` on Postgres, `PartnerRepository : EfRepository<SrmDbContext, Partner>` repository, initial migration, health check. DI via `AddSrmModuleServices` (the `AddAssetsModuleServices` pattern).

## Risks / Trade-offs

- **BankAccount in jsonb with no query/index** → acceptable in the slice; the "one official" rule lives in the app. Migrate to an owned table later if relational query becomes necessary.
- **Incomplete SmartEnum catalogues** (business values pending) → start with the minimum needed set; SmartEnum allows adding values without a schema migration (persisted by name).
- **Auditing with no user** → `LocalUserId` resolves to null while the User mirror does not exist; `CreatedBy` stays null. Tolerated by design (`NullCurrentUserProvider`); in dev, irrelevant.
- **Permission-key divergence between back and front** → mitigated by the manifest as the single source; the front consumes it via `/me`.

## Migration Plan

1. Add the project to `Talim.Erp.slnx` and remove `Class1.cs`.
2. Add `srmdb` in `AppHost.cs` and reference it on the `apigateway`.
3. The module's `ProjectReference` on the gateway + `AddSrmModuleServices` + manifest registration.
4. Generate the initial `SrmDbContext` migration; applied at startup via `EnsureSrmModuleDatabaseAsync` (the repo's pattern).
5. Rollback: additive module — revert the ProjectReferences and drop `srmdb`; nothing in the existing modules changes.

## Open Questions

- Final catalogue values (`PartnerStatus`, `PartnerType`, `RiskLevel`, `DueDiligenceStatus`, `ProgramArea`, `RedFlag`) — define the minimum set with the business during implementation.
- Does `BankAccount` land in this slice or right after the partner's basic Create? (default: included, since it is an encapsulated child of the aggregate).

## Addendum — post-implementation decisions

### 1. Naming: `Srm` module vs `Partner` aggregate

The module (`Talim.Erp.Srm`) is the umbrella for the whole SRM domain; `Partner` (partner_org) is the **first aggregate**, and `Campaign`, `Project`, `Contact`, `Note`, `Task` will follow within the same project. (During implementation the project was briefly named `Talim.Erp.Partner` before becoming `Talim.Erp.Srm` — hence the change name `add-partner-core`.) Naming rule (mirrors sadaqa's `Assets`):

- **Module-level → `Srm`**: `SrmDbContext`, `SrmDbContextFactory`, `SrmModuleExtensions` (`AddSrmModuleServices`/`EnsureSrmModuleDatabaseAsync`), `SrmPermissionManifest`, `SrmPermissions`, the `srmdb` database, `ApiContracts/Srm/`, `tests/Talim.Erp.Srm.*`.
- **Aggregate-level → `Partner`**: `Partner`, `PartnerRepository`, `PartnerDto`, `PartnerConfiguration`, `PartnerType/Status`, `PartnersListSpecification`, endpoints, `PartnerApiRoutes`, the `/api/partners` route.

**Permission keys** (dropped the `partner:partners` redundancy): `ModuleKey = "srm"`; `srm.access`, `srm:partners.read`, `srm:partners.manage`.

### 2. Infra fix: centralised Mediator registration on the gateway (pre-existing)

While testing `SetRolePermissions` (Identity) over HTTP, a `MissingMessageHandlerException` appeared. **Pre-existing** cause (not introduced by this change): each module called `AddMediator()`, and `IMediator` is registered with `TryAdd` (first-wins) → the first module's dispatcher (Notifications) won and only knew its own assembly's handlers, breaking cross-module routing (Identity and Srm included).

Fix — replicates the sadaqa_erp gateway pattern:

- The gateway gets the `Mediator.SourceGenerator` + calls `AddMediator()` **once** (in `AddMediatorServices`), generating an aggregated dispatcher that discovers the handlers of every referenced assembly.
- Removed `AddMediator()` + `Mediator.SourceGenerator` + `MediatorConfiguration.cs` from the 3 modules (Notifications/Identity/Srm); `[assembly: MediatorOptions(Namespace = "Talim.Erp.ApiGateway", ServiceLifetime = Scoped)]` moved to the gateway.
- Validated at runtime: `SetRolePermissions` and `CreatePartner` now route through the gateway.
