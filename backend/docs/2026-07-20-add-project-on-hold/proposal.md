## Why

The legacy app carries `Delayed` and `On Hold` as project statuses. They are **not** progress states — a project
can be `InProgress` and on hold at the same time — so folding them into the status enum would conflate two
independent statements (the D4 trap). This change models them as a **separate health axis**: an explicit
`IsOnHold` flag (a human pause) and a **computed** `IsDelayed` (past its end and not finished). The progress
machine is untouched.

## What Changes

- Add `Project.IsOnHold` (bool, born false) with `Hold(nowUtc)` / `Resume(nowUtc)` — idempotent, each raising a
  same-module domain event. On-hold is orthogonal to status: a project keeps its progress status while paused.
- Add a computed `IsDelayed` (not stored): a project is delayed when it has an end date, that end is in the past,
  and its status is not terminal (Completed / Rejected / Cancelled). An **ongoing** project (no end) is never
  delayed.
- Persist `IsOnHold` (new nullable-free bool column + migration; dev DB recreated). `IsDelayed` is derived at read
  time — never a column, never a job.
- Reads expose `isOnHold` and `isDelayed`.
- Add a `POST /api/projects/{id}/hold` endpoint carrying `{ isOnHold }` (the two-axis flip shape, like the
  contact set-active), gated by `srm:projects.manage`.
- The activity log records `OnHold` and `Resumed` actions, keeping the log complete.

## Capabilities

### New Capabilities
<!-- none -->

### Modified Capabilities
- `project-persistence`: adds the `IsOnHold` column.
- `project-api`: adds the on-hold endpoint and the `isOnHold`/`isDelayed` read fields.
- `project-lifecycle`: adds the on-hold health axis (flag + two events) as orthogonal to the status machine.
- `project-activity-log`: adds the `OnHold` and `Resumed` actions.

## Impact

- **Domain**: `Project.IsOnHold` + `Hold`/`Resume` (idempotent, events); a computed `IsDelayed(nowUtc)` helper (or
  a read-time projection in the mapper); two events `ProjectOnHeldDomainEvent` / `ProjectResumedDomainEvent`.
- **Application**: two `INotificationHandler`s writing `OnHold` / `Resumed` activity rows; a `SetProjectHold`
  command/handler; the mapper computes `isDelayed` (needs `TimeProvider`).
- **Infrastructure**: `ProjectConfiguration` — `IsOnHold` column; a migration.
- **Api / Contracts**: `SetProjectHoldEndpoint` (`POST .../hold`), `SetProjectHoldRequest { bool IsOnHold }`,
  `ProjectApiRoutes.Hold`; `isOnHold`/`isDelayed` on the DTO + response.
- **Tests**: Hold/Resume flip the flag + raise their events; `IsDelayed` true only for a past-end, non-terminal,
  non-ongoing project; the on-hold endpoint.

> Depends on `add-project-ongoing` (the `IsDelayed` derivation is born null-aware — an ongoing project is never
> delayed). Sequence: ongoing → on-hold.
