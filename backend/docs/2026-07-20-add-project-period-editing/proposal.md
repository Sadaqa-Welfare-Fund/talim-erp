## Why

Two gaps around a project's period, now that the code no longer depends on the start date (the `Year` field feeds
it):

1. "No end date" is ambiguous at the write boundary — an intended ongoing project and a forgotten end date read
   identically, both landing as ongoing silently.
2. The period is not editable at all: the update touches no date field. With the start date freed from the code
   (change `add-project-year-code-source`), the **whole period** can now be edited.

This change makes the period a first-class, validated, editable slice: a required `isOngoing` input on create and
update, validated against the end date (exactly one of them), and an update that opens **both** the start and end
dates. `isOngoing` is never stored — it is input-side validation plus a computed read (`endDate is null`), a single
source of truth.

## What Changes

- **`isOngoing`** — a required boolean on **create and update**, validated against `endDate` (exclusive-or):
  `true` ⇒ no end date; `false` ⇒ an end date is required. Contradictions are rejected. `isOngoing` is never
  persisted.
- **Update opens the whole period**: `PUT /api/projects/{id}` gains `startDate`, `endDate` and `isOngoing`. The
  start and end become editable (extend, shorten, shift, or go ongoing), under the exclusive-or rule and the
  `start ≤ end` rule. This is now safe because the **code takes its year from `Year`, not the start** — editing the
  start no longer desyncs the code.
- Reads expose a **computed** `isOngoing` (`= endDate is null`) on `ProjectDto` / `ProjectListItemDto` and their
  responses.
- No stored column, no migration. `Year` stays create-only (its edit is the deferred code-regeneration flow).

## Capabilities

### Modified Capabilities
- `project-api`: create requires `isOngoing` validated against `endDate`; the update opens the full period
  (`startDate` + `endDate` + `isOngoing`) under the same rule; reads expose a computed `isOngoing`.
- `project-persistence`: records that `isOngoing`, like `isDelayed`, is derived and never a column.

## Impact

- **Domain**: add `Project.IsOngoing => Period.EndDate is null` (pure). Add `Project.SetPeriod(DateTimeOffset start,
  DateTimeOffset? end)` — rebuilds `Period` via `ProjectPeriod.Create` (guarding `start ≤ end`, null end allowed).
  The start is now mutable; the code is untouched (its year is the frozen `Year`).
- **Application**:
  - `CreateProjectCommand` gains `bool IsOngoing`; its validator adds the exclusive-or rule.
  - `UpdateProjectCommand` gains `bool IsOngoing`, `DateTimeOffset? StartDate` (required — a project always has a
    start) and `DateTimeOffset? EndDate`; its validator adds the exclusive-or rule and the start-present rule; the
    handler calls `project.SetPeriod(start, end)` alongside `SetDetails`.
  - `ProjectDto` / `ProjectListItemDto` gain a computed `bool IsOngoing`; `ProjectMappers` maps it.
- **Api / Contracts**: `CreateProjectRequest` gains `bool IsOngoing`; `UpdateProjectRequest` gains `bool IsOngoing`
  + `DateTimeOffset? StartDate` + `DateTimeOffset? EndDate`; `ProjectResponse` / `ProjectListItemResponse` gain
  `bool IsOngoing`.
- **Infrastructure**: none — nothing new is stored.
- **Tests**: validator XOR on both create and update (four cells each); domain `IsOngoing` and `SetPeriod`
  (start-and-end rebuild, `start ≤ end` guard); update handler changes the period; mapper exposes `isOngoing`.

> Depends on `add-project-year-code-source` (start date freed from the code). No migration. `isOngoing` never
> persists — input validation + computed read, symmetric with `isDelayed`.
