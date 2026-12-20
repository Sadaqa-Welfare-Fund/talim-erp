## MODIFIED Requirements

### Requirement: The project is stored in one table

A Project SHALL persist to a `Projects` table carrying its computed code, title, references, period, priority,
status, money context, delivery goals, the transition audit columns, and an `IsOnHold` boolean (born false) for
the health axis. `IsDelayed` SHALL NOT be a column — it is derived at read time. SmartEnums persist by name.

#### Scenario: On-hold round-trips as a boolean column

- **WHEN** a project is held and read back in a fresh context
- **THEN** its `IsOnHold` column is true

#### Scenario: Delayed is not a column

- **WHEN** the Projects table is created
- **THEN** it has no `IsDelayed` column — the value is computed on read
