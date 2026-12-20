## MODIFIED Requirements

### Requirement: Every project domain event appends exactly one log record

Each Project domain event SHALL, through its same-module handler, append exactly one `ProjectActivityLog` record
describing the move, written through the bespoke repository and committing atomically with the state change. The
logged actions SHALL cover the whole event surface, including the pause health axis: `Created`, `Proposal`,
`Planned`, `InProgress`, `Completed`, `Rejected`, `Cancelled`, `Paused`, `Resumed`. The `Paused` record SHALL
carry the pause reason in its description. The record's `OccurredOnUtc` SHALL be the event's `OccurredOnUtc`. A
rejected or no-op move raises no event, so it appends no record.

#### Scenario: Pausing appends a Paused row with its reason

- **WHEN** a project is paused with a reason and the command commits
- **THEN** exactly one activity-log row exists for that project with action `Paused` and the reason in its
  description

#### Scenario: Resuming appends a Resumed row

- **WHEN** a paused project is resumed and the command commits
- **THEN** an activity-log row exists with action `Resumed`

#### Scenario: A lifecycle transition still appends its row

- **WHEN** a project is approved and the command commits
- **THEN** exactly one activity-log row exists with action `Planned` and the transition's timestamp
