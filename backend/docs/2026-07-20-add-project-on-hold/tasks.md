## 1. Domain

- [x] 1.1 `Project`: add `bool IsOnHold` (born false) + `Hold(DateTimeOffset nowUtc)` / `Resume(DateTimeOffset nowUtc)` — idempotent, each raising its event after a real flip (no-op raises nothing).
- [x] 1.2 Add a computed `bool IsDelayed(DateTimeOffset nowUtc)` on the aggregate (or leave the computation to the mapper): `Period.EndDate is not null && Period.EndDate < nowUtc && Status not in {Completed, Rejected, Cancelled}`.
- [x] 1.3 Add events `ProjectOnHeldDomainEvent` / `ProjectResumedDomainEvent` (`: DomainEventBase`, `ProjectId` + `OccurredOnUtc`).

## 2. Application

- [x] 2.1 Extend `ProjectLifecycleDomainEventHandlers` (or add) with handlers for OnHeld/Resumed writing `OnHold` / `Resumed` activity rows.
- [x] 2.2 `SetProjectHold` command (`{ Id, bool IsOnHold }`, `ITransactional`) + handler (`GetByIdAsync` NotFound; route to `Hold`/`Resume` with `nowUtc`; update; resolve names; return DTO).
- [x] 2.3 `ProjectMappers`: add `isOnHold` + computed `isDelayed` (mapper takes `nowUtc`); read handlers pass `TimeProvider.GetUtcNow()`.

## 3. Infrastructure

- [x] 3.1 `ProjectConfiguration`: `Property(p => p.IsOnHold).IsRequired()`.
- [x] 3.2 Regenerate the migration adding the `IsOnHold` column (dev DB recreated).

## 4. Api / Contracts / DTOs

- [x] 4.1 `ProjectApiRoutes.Hold` = `{Base}/{{id}}/hold`; `SetProjectHoldRequest { bool IsOnHold }`.
- [x] 4.2 `SetProjectHoldEndpoint` — `POST .../hold`, `Policies(srm:projects.manage)`, returns `ProjectResponse`.
- [x] 4.3 Add `IsOnHold` + `IsDelayed` to `ProjectDto`/`ProjectListItemDto` and `ProjectResponse`/`ProjectListItemResponse`; map them (isDelayed computed).

## 5. Tests

- [x] 5.1 Domain: `Hold`/`Resume` flip the flag + raise events (idempotent no-op raises none); `IsDelayed` true only for a past-end, non-terminal, non-ongoing project; ongoing never delayed.
- [x] 5.2 Application: OnHeld/Resumed handlers write the right action rows; `SetProjectHold` handler routes; mapper computes `isDelayed`.

## 6. Verify

- [x] 6.1 `dotnet build Talim.Erp.slnx` — 0 warnings, 0 errors (build proves the two new events have handlers).
- [x] 6.2 `dotnet test` — SRM domain + application unit + architecture green (integration where Docker is available).
