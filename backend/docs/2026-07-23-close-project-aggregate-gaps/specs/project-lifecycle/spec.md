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

A terminal project SHALL NOT be paused. Because aborting is permitted while paused, `Reject` and `Cancel` SHALL
clear the pause axis — the flag and all three audit fields — as part of terminalizing. The health axis describes a
project that is still running; once the project is over it has no health to report, and a terminal row left
carrying `IsPaused` would be published as paused by every read that exposes the flag.

`Resume` SHALL be bounded to the same live phases as `Pause`. The bound SHALL apply only to an actual resume:
asking to resume a project that is not paused SHALL remain the idempotent no-op described above, whatever its
status, so a caller is never refused for requesting a state the project already holds.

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

#### Scenario: Terminalizing a paused project ends the pause

- **WHEN** `Reject` or `Cancel` is called on a paused project
- **THEN** the project is no longer paused and its pause reason, actor and time are cleared, so no read exposes a
  terminal project as paused

#### Scenario: A terminal project cannot be resumed

- **WHEN** `Resume` is called on a project that is terminal and somehow still paused
- **THEN** the call is rejected as a business-rule violation, rather than clearing the audit and announcing a
  resume that did not happen

#### Scenario: Resuming what is not paused stays a no-op

- **WHEN** `Resume` is called on a project that is not paused, whatever its status
- **THEN** nothing changes and no event is raised — the request asks for the state the project already holds

## ADDED Requirements

### Requirement: A rejection records who rejected

Rejecting a project SHALL record the acting user. `Reject` accepts the actor, so the actor SHALL reach the
permanent record rather than being carried on the domain event and discarded — a decision made against someone's
proposal is the transition most worth attributing.

The record MAY be the activity log entry rather than a column: this requirement is about the actor being
recoverable at all, not about where it is stored. Approval already writes its actor into the log entry, and
rejection SHALL do the same.

#### Scenario: The rejection log entry names the actor

- **WHEN** a project is rejected by a known user
- **THEN** the activity log entry for that rejection identifies the user alongside the reason

#### Scenario: An unattributed rejection still reads cleanly

- **WHEN** a project is rejected with no acting user available
- **THEN** the log entry records the rejection and its reason without a malformed or empty attribution

### Requirement: Delivery goals cannot be negative

`TargetQty` and `BeneficiaryCount` SHALL reject a negative value wherever they are set, both at creation and on a
detail edit. Zero SHALL remain valid — a goal of none is a meaningful statement — and absent SHALL remain valid,
distinct from zero.

The aggregate enforces this itself rather than relying on its callers: the factory already validates the
substance of what it is given, and a parameter it accepts without checking reads as one that needs no check.

#### Scenario: A negative goal is refused at creation

- **WHEN** a project is created with a negative target quantity or beneficiary count
- **THEN** the creation fails rather than persisting the negative value

#### Scenario: A negative goal is refused on edit

- **WHEN** a project's details are replaced with a negative target quantity or beneficiary count
- **THEN** the edit fails and the previous values are unchanged

#### Scenario: Zero and absent remain valid

- **WHEN** a project is created or edited with a goal of zero, or with no goal at all
- **THEN** both are accepted, and zero is distinguishable from absent
