## Why

The Sadaqa product (SRM) has no business module yet — only Identity and Notifications. The heart of the domain is the **partner** (`partner_org`): registration + risk assessment, per-area recommendation, and a gate for approval to new projects. This change delivers the first vertical slice of the SRM module (`Talim.Erp.Srm`) — the **Partner** aggregate —, proving the clean-arch/CQRS architecture on the real domain and unblocking the following aggregates (contact, campaign, project, note/task) within the same module.

## What Changes

- New business module **`Talim.Erp.Srm`** (umbrella for the whole SRM domain) wired into the gateway and the AppHost (its own `srmdb` database), following the existing modules' pattern. `Partner` is the first aggregate.
- **`Partner`** aggregate (partner_org) with value objects (`EmailAddress`, `PhoneNumber`, `Address`), `SmartEnum` enums (`PartnerType`, `PartnerStatus`, `RiskLevel`, `DueDiligenceStatus`), loose assessment fields + behavioural methods, multi-value lists in `jsonb`, and `BankAccount` as an encapsulated child (jsonb, "one official account" invariant).
- **Create + Get + List** vertical slice end-to-end: FastEndpoints → Mediator (command/query + validator) → EF Core repository → Postgres.
- Permission-based authorization (`srm:partners.manage` / `srm:partners.read`) declared on the endpoints and registered in the module's permission manifest (`ModuleKey = "srm"`).
- Initial `srmdb` migration.
- **Infra fix (pre-existing)**: centralise the Mediator registration on the gateway (see design → Addendum), a prerequisite for cross-module routing to work.

Out of scope (future slices): contact, campaign, project, note/task, the Keycloak User mirror, and the fields that reference an internal user.

## Capabilities

### New Capabilities
- `partner-management`: partner registration and assessment — create, get by id and list (paged/filterable) partners, including risk profile, per-program-area recommendation and bank accounts.

### Modified Capabilities
<!-- None. Authz and persistence reuse existing abstractions without changing their requirements. -->

## Impact

- **New project**: `Services/Talim.Erp.Srm` (Api / Application / Domain / Infrastructure). Naming: module infrastructure = `Srm*` (`SrmDbContext`, `SrmModuleExtensions`, `SrmPermissionManifest`); aggregate = `Partner*`.
- **Solution**: `Talim.Erp.slnx` (the `/Services/` folder).
- **AppHost**: new `srmdb` on Postgres + reference on the `apigateway`.
- **Gateway**: `ProjectReference` for the module + service registration (`AddSrmModuleServices`) + permission manifest + ancillary outbox enrollment. Also: centralised Mediator registration (an infra fix that affects Notifications/Identity/Srm).
- **ApiContracts**: new requests/responses/routes in `Talim.Erp.ApiContracts/Srm`.
- **Dependencies**: reuses `Ardalis.SmartEnum`, `Ardalis.Specification`, EF Core, FastEndpoints, Mediator, FluentValidation (already in `Directory.Packages.props`).
- **No breaking changes** — additive module; the Mediator fix only repairs routing (no contract changes).
