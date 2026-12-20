## Why

`refine-project-pause` split the health axis into two endpoints (`POST /pause { reason }` + `POST /resume`) because
pause carried a **required** reason and resume carried nothing — the asymmetry justified two verbs. Making the pause
reason **optional** removes that asymmetry, and the split no longer earns its keep. A single flag endpoint is the
house convention for a boolean health axis — Contact already does exactly this with `POST .../active { isActive }`.

Merging `/pause` + `/resume` into one `POST /api/projects/{id}/pause { isPaused, reason? }` aligns Project's pause
axis with Contact's active axis and with the project status router (state carried in the body), at the cost of a
`reason` field that is ignored when `isPaused = false`.

## What Changes

- **BREAKING** (API) Replace `POST /api/projects/{id}/pause { reason }` and `POST /api/projects/{id}/resume` with a
  single `POST /api/projects/{id}/pause` carrying `{ isPaused, reason? }`. `isPaused = true` pauses (with an
  optional reason); `isPaused = false` resumes (reason ignored). Gated by `srm:projects.manage`, returns the whole
  project. Drop the `Resume` route.
- The pause **reason becomes optional**: `Pause` no longer requires a reason (mirrors `Cancel`, whose reason is
  already optional). A pause with no reason is legal; the activity log records "Project paused." without a reason.
- No change to the pause **rules**: still bounded to live phases (Proposal/Planned/InProgress), still blocks
  advancing but not aborting, still stamps `PausedByUserId`/`PausedOnUtc` and (when given) `PauseReason`, still
  freezes `IsDelayed`.

## Capabilities

### Modified Capabilities
- `project-api`: the two pause/resume endpoints become one `POST /{id}/pause { isPaused, reason? }`.
- `project-lifecycle`: the pause reason is optional.

## Impact

- **Domain**: `Project.Pause(string? reason, Guid? actor, DateTimeOffset nowUtc)` — drop the required-reason guard,
  stamp the trimmed reason when present (mirrors `Cancel`). `Resume` unchanged. `ProjectPausedDomainEvent.Reason`
  becomes nullable.
- **Application**: merge `PauseProjectCommand` + `ResumeProjectCommand` into `SetProjectPauseCommand(Id, bool
  IsPaused, string? Reason)` + one handler routing `IsPaused` → `Pause`/`Resume`. Validator drops the
  required-reason rule. The `Paused` activity handler writes the reason only when present.
- **Api / Contracts**: delete `ResumeProjectEndpoint`; `PauseProjectEndpoint` takes `{ isPaused, reason? }` and
  routes. `PauseProjectRequest` gains `bool IsPaused`; drop the `Resume` route constant.
- **Memory**: none — this brings Project's pause axis **into** the `status-model-by-aggregate-richness` convention
  (boolean health axis → one `POST .../<flag> { isX, ... }` endpoint, like Contact `/active`).
- **Tests**: merge the pause/resume handler tests; reason-optional pause; `isPaused=false` resumes and ignores a
  supplied reason.

> Reverts the two-endpoint shape of `refine-project-pause` (archived); no data migration (dev DB recreated). The
> aggregate's `Pause`/`Resume` methods and all pause rules stay.
