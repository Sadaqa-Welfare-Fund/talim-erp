## 1. Domain aggregate

- [x] 1.1 Add `Domain/Campaigns/Aggregates/CampaignActivityLog.cs` — `: AuditableEntity, IAggregateRoot`, private ctor, `CampaignId`/`Action`/`Description`/`OccurredOnUtc` with private setters, `public const int MaxDescriptionLength = 500`, and a `Create(Guid campaignId, string action, string description, DateTimeOffset occurredOnUtc)` factory that truncates inline. Guard the action/campaignId. No mutators. (Mirror `PartnerActivityLog`.)
- [x] 1.2 Add `Domain/Campaigns/Specifications/CampaignActivityByCampaignIdSpecification.cs` — filter by `CampaignId`, order by `OccurredOnUtc` descending, page (number/size), `AsNoTracking`.

## 2. Persistence

- [x] 2.1 Add `Application/Contracts/Persistence/ICampaignActivityLogRepository.cs` (`: IRepository<CampaignActivityLog>, IReadRepository<CampaignActivityLog>`).
- [x] 2.2 Add `Infrastructure/Repositories/CampaignActivityLogRepository.cs` (`: EfRepository<SrmDbContext, CampaignActivityLog>`).
- [x] 2.3 Add `Infrastructure/Persistence/Configurations/CampaignActivityLogConfiguration.cs` — table `CampaignActivityLogs`, `Action` max length, `Description` `HasMaxLength(CampaignActivityLog.MaxDescriptionLength)`, composite index on `(CampaignId, OccurredOnUtc)`, ignore `DomainEvents`.
- [x] 2.4 Add `DbSet<CampaignActivityLog> CampaignActivityLogs` to `SrmDbContext`.
- [x] 2.5 Register `ICampaignActivityLogRepository → CampaignActivityLogRepository` in `SrmModuleExtensions`.
- [x] 2.6 Generate the EF migration adding the `CampaignActivityLogs` table (no change to existing tables).

## 3. Event handlers write the log

- [x] 3.1 `CampaignLifecycleDomainEventHandlers` (Planned/Activated/Completed/Reopened/Archived/Restored): inject `ICampaignActivityLogRepository`; each handler builds its description and `AddAsync(CampaignActivityLog.Create(CampaignId, "<Action>", "<desc>", notification.OccurredOnUtc))`.
- [x] 3.2 `CampaignCreatedDomainEventHandler`: write action `Created` (description carries the name).
- [x] 3.3 Each handler now records durably; ensure exactly one row per event and one responsibility.

## 4. Read surface

- [x] 4.1 Add `Application/DTOs/CampaignActivityLogDto.cs` — `Id, Action, Description, OccurredOnUtc, CreatedBy`.
- [x] 4.2 Add `Application/Features/Campaigns/Queries/ListCampaignActivity/` — `ListCampaignActivityQuery(Guid CampaignId, int PageNumber, int PageSize)` + handler (runs the spec, `ListAsync` + `CountAsync`, maps to `PaginationResult<CampaignActivityLogDto>`).
- [x] 4.3 Add `CampaignActivityLogResponse` to ApiContracts and `CampaignApiRoutes.Activity` = `{Base}/{{id}}/activity`.
- [x] 4.4 Add `Api/Endpoints/Campaigns/GetCampaignActivityEndpoint.cs` — `GET .../activity`, binds page params + route id, `Policies(srm:campaigns.read)`, returns `PagedResponse<CampaignActivityLogResponse>`.

## 5. Tests

- [x] 5.1 Domain unit: `CampaignActivityLog.Create` sets the fields, truncates an over-long description, uses the supplied `occurredOnUtc`.
- [x] 5.2 Handler unit: each of the seven handlers, given its event, calls `AddAsync` once with the right action and the event's timestamp (mock the repository).
- [x] 5.3 Read: `CampaignActivityByCampaignIdSpecification` returns newest-first, scoped to the campaign (spec-level unit test over an in-memory list; integration where Docker is available).

## 6. Verify

- [x] 6.1 `dotnet build Talim.Erp.slnx` — 0 warnings, 0 errors.
- [x] 6.2 `dotnet test` — SRM Domain 196 (+6: activity-log factory + spec), SRM Application 165 (+7: one per event handler), Architecture fitness 15 — all green. Integration (Testcontainers) not run — Docker unavailable; the new `CampaignActivityLogs` table's `MigrateAsync` and the on-commit event→log dispatch need Docker to exercise end-to-end.
