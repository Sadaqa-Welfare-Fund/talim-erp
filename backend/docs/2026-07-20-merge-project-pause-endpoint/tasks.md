## 1. Domain

- [x] 1.1 `Project.Pause`: change signature to `Pause(string? reason, Guid? actorUserId, DateTimeOffset nowUtc)`; drop the required-reason guard; stamp `PauseReason = Normalize(reason)` (mirrors `Cancel`). Floor/advance-guard/audit unchanged.
- [x] 1.2 `ProjectPausedDomainEvent.Reason` → `string?`.
- [x] 1.3 `Resume` unchanged.

## 2. Application

- [x] 2.1 Replace `PauseProjectCommand` + `ResumeProjectCommand` with `SetProjectPauseCommand(Guid Id, bool IsPaused, string? Reason)` (`ITransactional`).
- [x] 2.2 `SetProjectPauseCommandHandler`: load (`NotFound`); `IsPaused ? Pause(Reason, actor, nowUtc) : Resume(nowUtc)`; update; resolve names; return DTO. Delete the two old handlers.
- [x] 2.3 `SetProjectPauseCommandValidator`: `Reason` max length only (no required-reason rule).
- [x] 2.4 `ProjectPausedDomainEventHandler`: write `"Project paused."` when the reason is null, `"Project paused: <reason>"` otherwise.

## 3. Api / Contracts

- [x] 3.1 Routes: drop `Resume`; keep `Pause = {Base}/{{id}}/pause`.
- [x] 3.2 `PauseProjectRequest { bool IsPaused, string? Reason }` (add `IsPaused`, make `Reason` optional).
- [x] 3.3 Delete `ResumeProjectEndpoint`; `PauseProjectEndpoint` maps route id + `{ isPaused, reason }` to `SetProjectPauseCommand`.

## 4. Tests

- [x] 4.1 Domain: pause with no reason succeeds (`PauseReason` null); pause with a reason stamps it; floor/advance-guard/abort/delay tests still hold.
- [x] 4.2 Application: merge the pause/resume handler tests — `IsPaused=true` pauses (optional reason), `IsPaused=false` resumes and ignores a supplied reason; validator has no required-reason rule.

## 5. Verify

- [x] 5.1 `dotnet build Talim.Erp.slnx` — 0 warnings, 0 errors.
- [x] 5.2 `dotnet test` — SRM domain + application unit + architecture green (integration where Docker is available).
