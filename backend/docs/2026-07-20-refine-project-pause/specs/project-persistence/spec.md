## MODIFIED Requirements

### Requirement: The project is stored in one table

A Project SHALL persist to a `Projects` table carrying its computed code, title, references, period, priority,
status, money context, delivery goals, the transition audit columns, an `IsPaused` boolean (born false) for the
health axis, and the pause-audit columns `PauseReason`, `PausedByUserId` and `PausedOnUtc` (all nullable — set
while paused, cleared on resume). `IsDelayed` SHALL NOT be a column — it is derived at read time. SmartEnums
persist by name.

#### Scenario: Pause round-trips as a boolean plus audit

- **WHEN** a project is paused with a reason and read back in a fresh context
- **THEN** its `IsPaused` column is true and `PauseReason`, `PausedByUserId`, `PausedOnUtc` are populated

#### Scenario: Resume clears the pause audit columns

- **WHEN** a paused project is resumed and read back
- **THEN** its `IsPaused` column is false and the three pause-audit columns are null

#### Scenario: Delayed is not a column

- **WHEN** the Projects table is created
- **THEN** it has no `IsDelayed` column — the value is computed on read
