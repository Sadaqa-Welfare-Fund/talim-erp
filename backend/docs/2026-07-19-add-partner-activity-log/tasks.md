## 1. Domain aggregate

- [x] 1.1 Add `Domain/PartnerActivityLogs/Aggregates/PartnerActivityLog.cs` — `: AuditableEntity, IAggregateRoot`, private ctor, `PartnerId`/`Action`/`Description`/`OccurredOnUtc` with private setters, and a `Create(Guid partnerId, string action, string description, DateTimeOffset occurredOnUtc)` factory. No mutators.
- [x] 1.2 Add a description-truncation guard (bounded max, e.g. 500) — a small static (`ActivityLogDescription.Truncate`) the factory calls, mirroring sadaqa. Guard the action/partnerId with GuardClauses.
- [x] 1.3 Add `Domain/PartnerActivityLogs/Specifications/PartnerActivityByPartnerIdSpecification.cs` — filter by `PartnerId`, order by `OccurredOnUtc` descending, page (number/size), `AsNoTracking`.

## 2. Persistence

- [x] 2.1 Add `Application/Contracts/Persistence/IPartnerActivityLogRepository.cs` (`: IRepository<PartnerActivityLog>, IReadRepository<PartnerActivityLog>`).
- [x] 2.2 Add `Infrastructure/Repositories/PartnerActivityLogRepository.cs` (`: EfRepository<SrmDbContext, PartnerActivityLog>`).
- [x] 2.3 Add `Infrastructure/Persistence/Configurations/PartnerActivityLogConfiguration.cs` — table `PartnerActivityLogs`, `Action`/`Description` max lengths, index on `PartnerId` and on `OccurredOnUtc` (or a composite), audit columns via the shared convention.
- [x] 2.4 Add `DbSet<PartnerActivityLog> PartnerActivityLogs` to `SrmDbContext`.
- [x] 2.5 Register `IPartnerActivityLogRepository → PartnerActivityLogRepository` in `SrmModuleExtensions`.
- [x] 2.6 Generate the EF migration adding the `PartnerActivityLogs` table (no change to existing tables).

## 3. Event handlers write the log

- [x] 3.1 `PartnerLifecycleDomainEventHandlers` (Activated/Suspended/Archived/Restored): inject `IPartnerActivityLogRepository`; each handler builds its description and `AddAsync(PartnerActivityLog.Create(PartnerId, "<Action>", "<desc>", notification.OccurredOnUtc))`.
- [x] 3.2 `PartnerGovernanceDomainEventHandlers` (MoU/Approved/Revoked/DueDiligence): same treatment — actions `MouSigned`, `Approved`, `ApprovalRevoked`, `DueDiligenceChanged` (the last includes the new status in the description).
- [x] 3.3 `PartnerCreatedDomainEventHandler`: write action `Created` (description carries the name).
- [x] 3.4 Keep the existing log lines or drop them — the handler now records durably; ensure each handler still has exactly one responsibility and writes exactly one row.

## 4. Read surface

- [x] 4.1 Add `Application/DTOs/PartnerActivityLogDto.cs` — `Id, Action, Description, OccurredOnUtc, CreatedBy`.
- [x] 4.2 Add `Application/Features/Partners/Queries/ListPartnerActivity/` — `ListPartnerActivityQuery(Guid PartnerId, int PageNumber, int PageSize)` + handler (runs the spec, `ListAsync` + `CountAsync`, maps to `PaginationResult<PartnerActivityLogDto>`) + a mapper.
- [x] 4.3 Add `PartnerActivityLogResponse` to ApiContracts and `PartnerApiRoutes.Activity` = `{Base}/{{id}}/activity`.
- [x] 4.4 Add `Api/Endpoints/Partners/GetPartnerActivityEndpoint.cs` — `GET .../activity`, binds page params + route id, `Policies(srm:partners.read)`, returns `PagedResponse<PartnerActivityLogResponse>`.

## 5. Tests

- [x] 5.1 Domain unit: `PartnerActivityLog.Create` sets the fields, truncates an over-long description, uses the supplied `occurredOnUtc`.
- [x] 5.2 Handler unit: each of the nine handlers, given its event, calls `AddAsync` once with the right action and the event's timestamp (mock the repository).
- [x] 5.3 Read: `ListPartnerActivity` handler returns newest-first, scoped to the partner, with a total count reflecting the whole log (integration where Docker is available; otherwise a spec-level unit test over an in-memory list).

## 6. Verify

- [x] 6.1 `dotnet build Talim.Erp.slnx` — 0 warnings, 0 errors.
- [x] 6.2 `dotnet test` — SRM Domain 183 (+6: activity-log factory + spec), SRM Application 158 (+9: one per event handler), Architecture fitness 15 — all green. Integration (Testcontainers) not run — Docker unavailable; the new `PartnerActivityLogs` table's `MigrateAsync` and the on-commit event→log dispatch need Docker to exercise end-to-end.
