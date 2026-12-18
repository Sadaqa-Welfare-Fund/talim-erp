## MODIFIED Requirements

### Requirement: Pause is a health flag orthogonal to the status machine

A project SHALL carry an `IsPaused` boolean, born false, moved only through the idempotent `Pause` and `Resume`
transitions — a human pause independent of the progress status. Pause is **bounded to live phases**: `Pause` is
legal only when the status is `Proposal`, `Planned` or `InProgress`; pausing a `Draft` or a terminal project
(`Rejected`, `Completed`, `Cancelled`) SHALL be a business-rule violation. A project keeps its progress status
while paused.

`Pause` SHALL carry audit — an **optional** `reason`, the acting user, and the time — stamping `PauseReason` (when
a reason is given), `PausedByUserId` and `PausedOnUtc`; `Resume` SHALL clear those three (the permanent record
lives in the activity log). Each of `Pause` and `Resume` SHALL raise a same-module domain event (with a
same-module handler); flipping to the state already held is a no-op that raises nothing. The domain reads no clock
— `nowUtc` is supplied by the handler.

Being paused SHALL **block advancing** but never **aborting**: `Approve`, `Start` and `Complete` SHALL be rejected
while the project is paused (it must be resumed first); `Reject` and `Cancel` SHALL remain allowed while paused.

#### Scenario: Pausing a live project stamps audit

- **WHEN** `Pause` is called on a `Planned` project that is not paused
- **THEN** `IsPaused` becomes true, the actor and time are stamped, the reason is stamped when given, a pause event
  is raised, and the progress status is unchanged

#### Scenario: Pausing without a reason is allowed

- **WHEN** `Pause` is called with no reason on a live project
- **THEN** the project is paused with `PauseReason` left null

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
