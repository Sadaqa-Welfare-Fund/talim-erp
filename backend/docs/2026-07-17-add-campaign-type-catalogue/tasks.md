## 1. Domain

- [x] 1.1 Create `Domain/Catalogues/CampaignTypes/Aggregates/CampaignType.cs` : `sealed class CampaignType : AuditableEntity, IAggregateRoot`, mirroring `PartnerType` — private parameterless ctor, private `CampaignType(string name, bool isActive)` setting `Id = Guid.NewGuid()`, `{ Name, IsActive }` with private setters, `Create(name, isActive = true)` (`Guard.Against.NullOrWhiteSpace`, `name.Trim()`), `Update(name, isActive)`, `Activate()`, `Deactivate()`

## 2. Persistence

- [x] 2.1 Create `Infrastructure/Persistence/Configurations/CampaignTypeConfiguration.cs` : `ToTable("CampaignTypes")`, `HasKey(t => t.Id)`, `Name` max 200 required, unique index on `Name`, `IsActive` required, `Ignore(t => t.DomainEvents)` — copy `PartnerTypeConfiguration`
- [x] 2.2 Add `DbSet<CampaignType> CampaignTypes => Set<CampaignType>()` to `SrmDbContext`
- [x] 2.3 Generate the migration `AddCampaignTypes` (`dotnet ef migrations add …`, `--context SrmDbContext`). Read the SQL: one table, the unique name index. If the design-time DB password is unavailable, pause rather than guess

## 3. Repository

- [x] 3.1 Create `Application/Contracts/Persistence/ICampaignTypeRepository.cs` : `IRepository<CampaignType>, IReadRepository<CampaignType>` with `ExistsAsync(Guid id, CancellationToken)`, the name-uniqueness lookup(s) the handlers need, and the list query — never a raw `IRepository<T>` in a handler (AGENTS.md rule #4)
- [x] 3.2 Create `Infrastructure/Repositories/CampaignTypeRepository.cs` : `EfRepository<SrmDbContext, CampaignType>`, mirroring `PartnerTypeRepository`
- [x] 3.3 Register `AddScoped<ICampaignTypeRepository, CampaignTypeRepository>()` in `SrmModuleExtensions`

## 4. DTO and mapper

- [x] 4.1 Create `Application/DTOs/CampaignTypeDto.cs` — `{ Id, Name, IsActive }` plus audit metadata, matching `PartnerTypeDto`
- [x] 4.2 Create `Application/Features/CampaignTypes/Mappers/CampaignTypeMappers.cs` (`internal static`) — `ToDto`

## 5. Bulk-create slice

- [x] 5.1 Create `Application/Features/CampaignTypes/Commands/CreateCampaignTypes/` — command (`IRequest<Result>, ITransactional`) taking a list of items each with a name
- [x] 5.2 Validator: each item name required/max 200; the request rejected whole if any item omits its name
- [x] 5.3 Handler: skip names already present (case-insensitive) and duplicates within the request; persist the rest via the repository; idempotent, single transaction — mirror `CreatePartnerTypes`

## 6. Update slice

- [x] 6.1 Create `Application/Features/CampaignTypes/Commands/UpdateCampaignType/` — full-replace of name + active state
- [x] 6.2 Validator: name required/max 200
- [x] 6.3 Handler: `NotFound` when the id matches no row; reject a name that collides with another row (case-insensitive); `Update(name, isActive)` and persist

## 7. Read slices

- [x] 7.1 Create `Application/Features/CampaignTypes/Queries/GetCampaignType/` — by id, `NotFound` when absent, `srm:catalogues.read`
- [x] 7.2 Create `Application/Features/CampaignTypes/Queries/ListCampaignTypes/` — ordered by name, optional active-state filter via a specification

## 8. Endpoints and contracts

- [x] 8.1 Create `Shared/Talim.Erp.ApiContracts/Srm/Constants/CampaignTypeApiRoutes.cs` + the request/response records
- [x] 8.2 Create `Api/Endpoints/CampaignTypes/` — bulk-create (`POST`, `srm:catalogues.manage`, 201 no body), update (`PUT /{id}`, `srm:catalogues.manage`), get (`GET /{id}`, `srm:catalogues.read`), list (`GET`, `srm:catalogues.read`). Map results through the shared result mapper, not a hand-rolled status switch

## 9. Catalogue directory

- [x] 9.1 Add the `campaignType` entry to `Api/Endpoints/Catalogues/GetCataloguesEndpoint.cs`, sourced from the CampaignTypes table (active rows) as `{ id, name }`, and update its summary text to name campaign type among the database-backed catalogues

## 10. Tests

- [x] 10.1 `Talim.Erp.Srm.Application.UnitTests` — the create and update validators
- [x] 10.2 `Talim.Erp.Srm.Infrastructure.IntegrationTests` — bulk-create skip-existing idempotency, unique-name enforcement, list active-state filter, and the directory `campaignType` entry, on real Postgres via Testcontainers
- [x] 10.3 Build clean (warnings-as-errors) and all tests green — the definition of done
