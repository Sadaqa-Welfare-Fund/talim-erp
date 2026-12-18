## RENAMED Requirements

- FROM: `### Requirement: On-hold is a health flag orthogonal to the status machine`
- TO: `### Requirement: Pause is a health flag orthogonal to the status machine`

## MODIFIED Requirements

### Requirement: Pause is a health flag orthogonal to the status machine

A project SHALL carry an `IsPaused` boolean, born false, moved only through the idempotent `Pause` and `Resume`
transitions — a human pause independent of the progress status. Pause is **bounded to live phases**: `Pause` is
legal only when the status is `Proposal`, `Planned` or `InProgress`; pausing a `Draft` or a terminal project
(`Rejected`, `Completed`, `Cancelled`) SHALL be a business-rule violation. A project keeps its progress status
while paused.

`Pause` SHALL carry audit — a required `reason`, the acting user, and the time — stamping `PauseReason`,
`PausedByUserId` and `PausedOnUtc`; `Resume` SHALL clear those three (the permanent record lives in the activity
log). Each of `Pause` and `Resume` SHALL raise a same-module domain event (with a same-module handler); flipping
to the state already held is a no-op that raises nothing. The domain reads no clock — `nowUtc` is supplied by the
handler.

Being paused SHALL **block advancing** but never **aborting**: `Approve`, `Start` and `Complete` SHALL be rejected
while the project is paused (it must be resumed first); `Reject` and `Cancel` SHALL remain allowed while paused.

#### Scenario: Pausing a live project stamps audit

- **WHEN** `Pause` is called with a reason on a `Planned` project that is not paused
- **THEN** `IsPaused` becomes true, the reason, actor and time are stamped, a pause event is raised, and the
  progress status is unchanged

#### Scenario: Pausing a draft is rejected

- **WHEN** `Pause` is called on a `Draft` project
- **THEN** the call is rejected as a business-rule violation and the project is not paused

#### Scenario: Pausing a terminal project is rejected

- **WHEN** `Pause` is called on a `Completed`, `Rejected` or `Cancelled` project
- **THEN** the call is rejected as a business-rule violation

#### Scenario: Resuming clears the audit

- **WHEN** `Resume` is called on a paused project
- **THEN** `IsPaused` becomes false, the pause reason/actor/time are cleared, and a resume event is raised

#### Scenario: Pause is idempotent

- **WHEN** `Pause` is called on a project already paused
- **THEN** it stays paused and no event is raised

#### Scenario: Advancing while paused is blocked

- **WHEN** `Approve`, `Start` or `Complete` is called on a paused project
- **THEN** the transition is rejected ("resume before advancing") and the status is unchanged

#### Scenario: Aborting while paused is allowed

- **WHEN** `Reject` or `Cancel` is called on a paused project
- **THEN** the transition proceeds and the project moves to its terminal state

### Requirement: Delayed is computed, never stored

A project SHALL report `IsDelayed` as a derived value, not a stored column: it is delayed when it has an end date,
that end is before now, its status is not terminal (Completed, Rejected or Cancelled), **and it is not paused**. An
ongoing project (no end date) SHALL never be delayed, and a paused project SHALL never be delayed — a pause freezes
the clock. The value SHALL be computed at read time against the current clock — never persisted and never
maintained by a background job.

#### Scenario: A past-end active project is delayed

- **WHEN** a project with an end date in the past has a non-terminal status and is not paused
- **THEN** it reports `isDelayed` true

#### Scenario: A paused project is never delayed

- **WHEN** a project with a past end date is paused
- **THEN** it reports `isDelayed` false — the pause freezes the clock

#### Scenario: An ongoing project is never delayed

- **WHEN** a project has no end date
- **THEN** it reports `isDelayed` false regardless of the clock

#### Scenario: A completed project is not delayed

- **WHEN** a project with a past end date is Completed
- **THEN** it reports `isDelayed` false
