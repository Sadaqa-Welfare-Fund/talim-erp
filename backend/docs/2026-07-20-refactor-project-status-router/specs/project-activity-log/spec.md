## MODIFIED Requirements

### Requirement: Every project domain event appends exactly one log record

Each Project domain event SHALL, through its same-module handler, append exactly one `ProjectActivityLog` record
describing the move, committing atomically with the state change. The action labels SHALL use the state
vocabulary reached (or the health verb for the on-hold axis): `Created`, `Proposal`, `Planned`, `InProgress`,
`Completed`, `Rejected`, `Cancelled`, `OnHold`, `Resumed`. The record's `OccurredOnUtc` SHALL be the event's
`OccurredOnUtc`. A rejected or no-op move raises no event, so it appends no record.

#### Scenario: Approving appends a Planned row

- **WHEN** a project is approved (target Planned) and the command commits
- **THEN** exactly one activity-log row exists with action `Planned` and the transition's timestamp

#### Scenario: The health actions are logged

- **WHEN** a project is put on hold and later resumed
- **THEN** activity-log rows exist with actions `OnHold` and `Resumed`

#### Scenario: Creation appends a Created row

- **WHEN** a project is created and the command commits
- **THEN** an activity-log row exists with action `Created`
