## 1. Domain

- [x] 1.1 `Project`: rename `IsOnHold → IsPaused`. Add pause-audit fields `PauseReason` (string?), `PausedByUserId` (Guid?), `PausedOnUtc` (DateTimeOffset?).
- [x] 1.2 `Hold → Pause(string reason, Guid? actor, DateTimeOffset nowUtc)`: guard `Status ∈ {Proposal, Planned, InProgress}` (else `BusinessRuleViolationException`); guard non-empty reason; idempotent (already paused → no-op, no event); stamp `IsPaused=true` + the three audit fields; raise `ProjectPausedDomainEvent`.
- [x] 1.3 `Resume(DateTimeOffset nowUtc)`: idempotent (not paused → no-op); set `IsPaused=false`, clear the three audit fields; raise `ProjectResumedDomainEvent`.
- [x] 1.4 Advance-guard: `Approve`, `Start`, `Complete` throw `BusinessRuleViolationException` ("resume before advancing") when `IsPaused`. `Reject` and `Cancel` unchanged (abort allowed while paused).
- [x] 1.5 `IsDelayed(nowUtc)`: add `&& !IsPaused` to the existing predicate.
- [x] 1.6 Rename event `ProjectOnHeldDomainEvent → ProjectPausedDomainEvent`; carry `Reason` and `ActorUserId` (mirrors reject/cancel events). `ProjectResumedDomainEvent` kept.

## 2. Application

- [x] 2.1 Activity handlers: `ProjectPausedDomainEventHandler` writes action `Paused` with the reason in the description; `ProjectResumedDomainEventHandler` writes `Resumed`.
- [x] 2.2 Replace `SetProjectHold` with `PauseProjectCommand(Guid Id, string Reason)` + validator (reason required) + handler (`GetByIdAsync` NotFound; `Pause(reason, actor, nowUtc)` with actor from `ICurrentUserContext`; update; resolve names; return DTO).
- [x] 2.3 Add `ResumeProjectCommand(Guid Id)` + handler (`Resume(nowUtc)`).
- [x] 2.4 `ProjectMappers`: `isOnHold → isPaused`; add `pauseReason`, `pausedByUserId`, `pausedOnUtc`; `isDelayed` already flows through `IsDelayed(nowUtc)`.

## 3. Infrastructure

- [x] 3.1 `ProjectConfiguration`: rename the `IsOnHold` property mapping to `IsPaused`; add the three nullable pause-audit columns (`PauseReason` max length, `PausedByUserId` no FK, `PausedOnUtc`).
- [x] 3.2 Regenerate the migration (dev DB recreated).

## 4. Api / Contracts / DTOs

- [x] 4.1 Routes: drop `Hold`; add `Pause = {Base}/{{id}}/pause` and `Resume = {Base}/{{id}}/resume`. Replace `SetProjectHoldRequest` with `PauseProjectRequest { string Reason }` (resume takes no body).
- [x] 4.2 Replace `SetProjectHoldEndpoint` with `PauseProjectEndpoint` (`POST .../pause`, reason body) and `ResumeProjectEndpoint` (`POST .../resume`), both `Policies(srm:projects.manage)`, returning `ProjectResponse`.
- [x] 4.3 DTOs/Responses: `IsOnHold → IsPaused`; add `PauseReason`, `PausedByUserId`, `PausedOnUtc` to `ProjectDto`/`ProjectResponse` (list item keeps `IsPaused` + `IsDelayed`, no audit detail). Map them.

## 5. Tests

- [x] 5.1 Domain: pause floor (Proposal/Planned/InProgress legal; Draft + terminal rejected); pause stamps audit + raises event; resume clears audit + raises event; idempotent no-op raises none; advance blocked while paused (Approve/Start/Complete); abort allowed while paused (Reject/Cancel); `IsDelayed` false while paused.
- [x] 5.2 Application: Paused/Resumed handlers write the right rows (Paused carries reason); `PauseProject` validator requires reason; Pause/Resume handlers route; mapper exposes `isPaused` + audit.

## 6. Verify

- [x] 6.1 `dotnet build Talim.Erp.slnx` — 0 warnings, 0 errors (build proves the renamed events have handlers).
- [x] 6.2 `dotnet test` — SRM domain + application unit + architecture green (integration where Docker is available).
