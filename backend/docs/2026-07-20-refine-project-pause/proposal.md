## Why

The shipped on-hold axis (`IsOnHold` flag, `Hold`/`Resume`, `POST /hold`) modelled pause as a bare, always-legal
toggle that gates nothing. Talking through the real domain refined it into a richer, still-orthogonal rule:

- Pause is the app's word — **Paused**, not "on hold".
- A project pauses only in a **live** phase (`Proposal`, `Planned`, `InProgress`) — never a Draft, never terminal.
- A paused project **must resume before it can advance** (`Approve`/`Start`/`Complete` are blocked while paused),
  but it may always be **aborted** while paused (`Reject`/`Cancel` pass).
- Pause carries **audit** — a reason, who paused, and when.
- A paused project is **not counted as delayed** — the clock is frozen while paused.

This is a refinement of the same orthogonal axis, not a new one: pause stays a flag beside the progress machine,
never a status. It supersedes the vocabulary and the always-legal semantics of the on-hold change.

## What Changes

- **BREAKING** Rename the health axis to **Paused**: `IsOnHold → IsPaused`, `Hold → Pause`, `Resume` kept;
  `ProjectOnHeldDomainEvent → ProjectPausedDomainEvent` (`ProjectResumedDomainEvent` kept); activity action
  `OnHold → Paused` (`Resumed` kept).
- Pause becomes **bounded**: legal only from `Proposal`, `Planned`, `InProgress` (floor Proposal, ceiling
  pre-terminal). Pausing a Draft or a terminal project is a business-rule violation.
- Pause **carries audit**: `Pause(reason, actor, nowUtc)` stamps `PauseReason`, `PausedByUserId`, `PausedOnUtc`.
  `Resume(nowUtc)` clears the three (the permanent record lives in the activity log). Reason is required.
- Pause **freezes advance**: `Approve`, `Start`, `Complete` are rejected while paused ("resume first"); `Reject`
  and `Cancel` are always allowed (aborting is never blocked).
- `IsDelayed` gains a term: `... && status non-terminal && !IsPaused` — a paused project is never delayed.
- **BREAKING** (API) `POST /hold { isOnHold }` becomes two endpoints: `POST /api/projects/{id}/pause { reason }`
  and `POST /api/projects/{id}/resume`. Reads expose `isPaused` + the pause audit + the (now pause-aware)
  `isDelayed`.

## Capabilities

### New Capabilities
<!-- none -->

### Modified Capabilities
- `project-lifecycle`: the health flag is renamed and bounded, pause carries audit and freezes advance transitions;
  `isDelayed` is pause-aware.
- `project-api`: `/hold` becomes `/pause` (reason-carrying) + `/resume`; reads expose the pause audit.
- `project-activity-log`: the health actions become `Paused` (with reason) / `Resumed`.
- `project-persistence`: `IsOnHold → IsPaused` plus the three pause-audit columns; `IsDelayed` still not a column.

## Impact

- **Domain**: `Project` — rename `IsOnHold → IsPaused`; `Hold → Pause(reason, actor, nowUtc)` guarding the live
  phases and stamping the three audit fields; `Resume(nowUtc)` clears them; add a paused-guard to `Approve`/`Start`/
  `Complete` (not `Reject`/`Cancel`); `IsDelayed` adds `&& !IsPaused`. Events renamed (`ProjectPausedDomainEvent`).
- **Application**: `SetProjectHold` → `PauseProject { Id, Reason }` + `ResumeProject { Id }` handlers; activity
  handlers write `Paused`/`Resumed`; mapper exposes `isPaused` + audit.
- **Infrastructure**: rename the `IsOnHold` column to `IsPaused`; add `PauseReason`/`PausedByUserId`/`PausedOnUtc`;
  migration (dev DB recreated).
- **Api / Contracts / DTOs**: `/hold` → `/pause` + `/resume`; `PauseProjectRequest { Reason }`; DTOs/responses
  `IsPaused` + audit fields.
- **Memory**: none new — this stays within `status-model-by-aggregate-richness` (orthogonal health axis).
- **Tests**: floor/ceiling of pause, advance blocked while paused, abort allowed while paused, delayed frozen by
  pause, audit stamped on pause and cleared on resume, reason required.

> Depends on `refactor-project-status-router` (the `Proposal` floor name comes from the rename). Sequence it after
> the router. Supersedes `add-project-on-hold`'s vocabulary and always-legal semantics — no data migration (dev DB
> recreated).
