## 1. Domain

- [x] 1.1 `Project`: add pure `public bool IsOngoing => Period.EndDate is null;`.
- [x] 1.2 `Project`: add `SetPeriod(DateTimeOffset start, DateTimeOffset? end)` — `Period = ProjectPeriod.Create(start, end)` (reuses the `start <= end` guard and null-end allowance). No domain event (a detail edit). The code is untouched (its year is the frozen `Year`).

## 2. Application — create

- [x] 2.1 `CreateProjectCommand`: add `bool IsOngoing`.
- [x] 2.2 `CreateProjectCommandValidator`: add the exclusive-or rule — `IsOngoing == true` requires `EndDate` null; `IsOngoing == false` requires `EndDate` present. Keep the existing "end not before start when present" and Year rules.
- [x] 2.3 Handler unchanged past validation — `EndDate` already flows into the period; `IsOngoing` is validator-only.

## 3. Application — update

- [x] 3.1 `UpdateProjectCommand`: add `bool IsOngoing`, `DateTimeOffset? StartDate`, `DateTimeOffset? EndDate`.
- [x] 3.2 `UpdateProjectCommandValidator`: `StartDate` required (`NotNull`); the exclusive-or rule; end-not-before-start when present.
- [x] 3.3 `UpdateProjectCommandHandler`: call `project.SetPeriod(request.StartDate!.Value, request.EndDate)` alongside `project.SetDetails(...)`.

## 4. Application — read

- [x] 4.1 `ProjectDto` / `ProjectListItemDto`: add `bool IsOngoing`.
- [x] 4.2 `ProjectMappers`: map `p.IsOngoing` into both DTOs and pass through the DTO → response mappers.

## 5. Api / Contracts

- [x] 5.1 `CreateProjectRequest`: add `bool IsOngoing`.
- [x] 5.2 `UpdateProjectRequest`: add `bool IsOngoing` + `DateTimeOffset? StartDate` + `DateTimeOffset? EndDate`.
- [x] 5.3 `ProjectResponse` / `ProjectListItemResponse`: add `bool IsOngoing`.

## 6. Tests

- [x] 6.1 Domain: `IsOngoing` true with no end / false with an end; `SetPeriod` sets start+end preserving nothing else, and rejects an end before the start.
- [x] 6.2 Application: create validator XOR (four cells); update validator XOR + start-required; update handler changes the period; mapper exposes `isOngoing`.

## 7. Verify

- [x] 7.1 `dotnet build Talim.Erp.slnx` — 0 warnings, 0 errors.
- [x] 7.2 `dotnet test` — SRM domain + application unit + architecture green (integration where Docker is available).
