## MODIFIED Requirements

### Requirement: Every project domain event appends exactly one log record

Each Project domain event SHALL, through its same-module handler, append exactly one `ProjectActivityLog` record
describing the move, written through the bespoke repository and committing atomically with the state change. The
logged actions SHALL cover the whole event surface, including the on-hold health axis: `Created`, `Submitted`,
`Approved`, `Rejected`, `Started`, `Completed`, `Cancelled`, `OnHold`, `Resumed`. The record's `OccurredOnUtc`
SHALL be the event's `OccurredOnUtc`. A rejected or no-op move raises no event, so it appends no record.

#### Scenario: Holding appends a log row

- **WHEN** a project is put on hold and the command commits
- **THEN** exactly one activity-log row exists for that project with action `OnHold`

#### Scenario: Resuming appends a log row

- **WHEN** a project on hold is resumed and the command commits
- **THEN** an activity-log row exists with action `Resumed`

#### Scenario: A lifecycle transition still appends its row

- **WHEN** a project is approved and the command commits
- **THEN** exactly one activity-log row exists with action `Approved` and the transition's timestamp
