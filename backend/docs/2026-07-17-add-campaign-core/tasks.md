## 1. Domain — status, period, aggregate

- [x] 1.1 Create `Domain/Campaigns/Enums/CampaignStatus.cs` : `sealed class CampaignStatus : SmartEnum<CampaignStatus>, ICatalogue`, members `Draft(1) Planned(2) Active(3) Completed(4) Archived(5)`, `Id => Name`, `DisplayName` — mirror `PartnerStatus`
- [x] 1.2 Create `Domain/Campaigns/ValueObjects/CampaignPeriod.cs` : holds `StartDate`/`EndDate`, `TryCreate(start, end)` returning a failure when `start > end` (for the validator), `Create(start, end)` throwing on the same (for the mapper) — the single rule written once (`vo-trycreate-single-source`)
- [x] 1.3 Create `Domain/Campaigns/Aggregates/Campaign.cs` : `sealed class Campaign : AuditableEntity, IAggregateRoot`, in the Contact mould — private parameterless ctor, private core ctor, `{ Name, Description?, CampaignTypeId, Period, Status, ManagerUserId? }` with private setters
- [x] 1.4 Add the factory `Create(name, nowUtc, campaignTypeId, period, initialStatus = null)` : guards on name/type/period; default `Draft`, reject any initial status other than `Draft | Active` with `BusinessRuleViolationException`; `RegisterDomainEvent(new CampaignCreatedDomainEvent(...))`
- [x] 1.5 Add the focused setters an update uses — `Rename`, `SetDescription`, `SetType`, `SetPeriod`, `SetManager` — each guarding its own input; none touches `Status`
- [x] 1.6 Add the guarded transitions, each throwing `BusinessRuleViolationException` on an illegal move: `Plan` (Draft→Planned), `Activate` (Draft|Planned→Active), `Complete` (Active→Completed), `Reopen` (Completed→Active), `Archive` (≠Archived→Archived, **unconditional** — comment that it is deliberately decoupled from any future projects), `Restore` (Archived→Active). No domain event on transitions, as Partner/Contact
- [x] 1.7 Create `Domain/Campaigns/Events/CampaignCreatedDomainEvent.cs` **and** its `INotificationHandler` — an event without a handler fails the Mediator generator (MSG0005); they are one unit

## 2. Persistence

- [x] 2.1 Create `Infrastructure/Persistence/Configurations/CampaignConfiguration.cs` : `ToTable("Campaigns")`, `HasKey(c => c.Id)`, `Name` max 300 required, `Description` max 2000, `Ignore(c => c.DomainEvents)`, indexes on `Name` and `Status`
- [x] 2.2 Map `Status` by name: `HasConversion(s => s.Name, v => CampaignStatus.FromName(v, ignoreCase: true))`, max 30, required
- [x] 2.3 Map `CampaignTypeId`: required, `HasOne<CampaignType>().WithMany().HasForeignKey(c => c.CampaignTypeId).OnDelete(DeleteBehavior.Restrict)`, `HasIndex`
- [x] 2.4 Map `Period` with `OwnsOne(c => c.Period, …)`: `StartDate`/`EndDate` via `HasColumnName` (not the `Period_` convention), both `IsRequired`, `HasIndex(p => p.StartDate)`; `Navigation(c => c.Period).IsRequired()`. Not jsonb — the list filters by date. Carry the `PartnerConfiguration.Address` comment's reasoning
- [x] 2.5 Map `ManagerUserId` as an optional `Guid` with **no** foreign key; comment that it is intentionally unconstrained until the Identity module exists
- [x] 2.6 Add `DbSet<Campaign> Campaigns => Set<Campaign>()` to `SrmDbContext`
- [x] 2.7 Generate the migration `AddCampaigns` (`--context SrmDbContext`). Read the SQL: one table, the type FK, the two date columns + their index, the name/status/type indexes. If the design-time DB password is unavailable, pause rather than guess

## 3. Repository

- [x] 3.1 Create `Application/Contracts/Persistence/ICampaignRepository.cs` : `IRepository<Campaign>, IReadRepository<Campaign>`, plus the list query. **No** `GetWithReferencesAsync` — a campaign holds no collections; comment why, so no one adds one by symmetry with Contact/Partner
- [x] 3.2 Create `Infrastructure/Repositories/CampaignRepository.cs` : `EfRepository<SrmDbContext, Campaign>`
- [x] 3.3 Register `AddScoped<ICampaignRepository, CampaignRepository>()` in `SrmModuleExtensions`

## 4. Permissions

- [x] 4.1 Add `Campaigns { Read = "srm:campaigns.read", Manage = "srm:campaigns.manage" }` to `Infrastructure/Authorization/SrmPermissions.cs`
- [x] 4.2 Declare both keys in `SrmPermissionManifest` — without which `PermissionKeyConsistencyTests` fails

## 5. DTOs and mapper

- [x] 5.1 Create `Application/DTOs/CampaignDto.cs` — the full campaign, `CatalogueRefDto` (`{ id, name }`) for the type, the period as start/end, the status as `{ id, name }`
- [x] 5.2 Create `Application/DTOs/CampaignListItemDto.cs` — what a list row shows, including the type ref
- [x] 5.3 Create `Application/Features/Campaigns/Mappers/CampaignMappers.cs` (`internal static`) — `ToDto`, `ToListItemDto`, `ToPeriod` (via `CampaignPeriod.Create`), `ToStatus`
- [x] 5.4 Create the campaign-type name resolver (mirroring the Partner/Contact resolvers) — resolves the type's name for the DTO and for list rows

## 6. Create slice

- [x] 6.1 Create `Application/Features/Campaigns/Commands/CreateCampaign/` — command (`IRequest<Result<CampaignDto>>, ITransactional`) carrying name, type id, start, end, optional description, optional manager, optional initial status
- [x] 6.2 Validator: name required/max 300, description max 2000, type id required (`Must(id => id is {} v && v != Guid.Empty)` — `NotEmpty` on `Guid?` compares to null and lets `Guid.Empty` through), start and end required, `end >= start` via `CampaignPeriod.TryCreate`, initial-status membership restricted to `{Draft, Active}`
- [x] 6.3 Handler: verify the type id exists via `ICampaignTypeRepository.ExistsAsync`, returning `Result.Invalid` naming the field on failure; do **not** validate the manager id (comment why); build via `Campaign.Create(...)` + setters; persist; resolve names; return the DTO

## 7. Read slices

- [x] 7.1 Create `Application/Features/Campaigns/Queries/GetCampaign/` — by id via `GetByIdAsync`, `Result.NotFound()` when absent, name resolved
- [x] 7.2 Create `Application/Features/Campaigns/Queries/ListCampaigns/` — query (search, status, campaignTypeIds, from, to, includeArchived, page number/size) + handler + validator + `CampaignsListSpecification`
- [x] 7.3 In the handler, parse the status via `TryFromName` → `Result.Invalid` on an unknown value (not in the validator — the same split Contact uses)
- [x] 7.4 In the specification: `campaignTypeIds` as membership (`Contains`), `status` equality when supplied, date overlap `Period.StartDate <= to && Period.EndDate >= from` with each bound independent, and `Status != Archived` unless `includeArchived`; order by name; the count shares the specification with the page

## 8. Update slice

- [x] 8.1 Create `Application/Features/Campaigns/Commands/UpdateCampaign/` — one full-replace command taking name, type id, start, end, optional description, optional manager. Status is **not** a field
- [x] 8.2 Validator: same rules as create minus the initial status
- [x] 8.3 Handler: `NotFound` when absent; verify the type id exists; apply the focused setters (`Rename`/`SetDescription`/`SetType`/`SetPeriod`/`SetManager`); persist; return the DTO

## 9. Status slice

- [x] 9.1 Create `Application/Features/Campaigns/Commands/ChangeCampaignStatus/` — command naming the target status
- [x] 9.2 Validator: the target status names a known `CampaignStatus`
- [x] 9.3 Handler: load by id (`NotFound` when absent); `FromName` the target; route to the guarded transition — target `Active` is `Restore` from Archived, `Reopen` from Completed, else `Activate`; `Planned`→`Plan`; `Completed`→`Complete`; `Archived`→`Archive`; `Draft` is unreachable → `Result.Invalid`. Mirror `ChangePartnerStatusCommandHandler`

## 10. Endpoints and contracts

- [x] 10.1 Create `Shared/Talim.Erp.ApiContracts/Srm/Constants/CampaignApiRoutes.cs` + the create/update/change-status requests and the campaign response
- [x] 10.2 Create `Api/Endpoints/Campaigns/` — `POST /api/campaigns`, `GET /api/campaigns/{id}`, `GET /api/campaigns`, `PUT /api/campaigns/{id}`, `PUT /api/campaigns/{id}/status`, each with its `PermissionPolicy.For(...)` and the shared result mapper

## 11. Catalogue directory

- [x] 11.1 Add the `campaignStatus` entry to `GetCataloguesEndpoint.cs`, sourced from the `CampaignStatus` SmartEnum as `{ id, name }`, and update its summary text to name campaign status among the SmartEnum-sourced catalogues

## 12. Tests

- [x] 12.1 `Talim.Erp.Srm.Domain.UnitTests` — the `CampaignStatus` transitions (each legal move and a representative illegal one), the `CampaignPeriod` invariant, the create-status restriction
- [x] 12.2 `Talim.Erp.Srm.Application.UnitTests` — the create/update/list validators
- [x] 12.3 `Talim.Erp.Srm.Infrastructure.IntegrationTests` — the period `OwnsOne` round-trip and date-overlap SQL, the full-replace edit, the status routing, and the list filters (type membership, overlap, include-archived, count), on real Postgres via Testcontainers
- [x] 12.4 Build clean (warnings-as-errors) and all tests green — the definition of done
