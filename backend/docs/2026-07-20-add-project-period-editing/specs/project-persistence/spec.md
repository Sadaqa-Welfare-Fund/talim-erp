## MODIFIED Requirements

### Requirement: The project is stored in one table

The system SHALL persist a project as a single row in a `Projects` table, carrying its unique code, its program
`Year`, title, type reference, campaign reference, partner reference, country reference, region, period, priority,
status, manager, description, currency reference, exchange rate, its optional delivery goals, an `IsPaused` boolean
(born false) for the health axis, and the pause-audit columns `PauseReason`, `PausedByUserId` and `PausedOnUtc`
(all nullable). Neither `IsDelayed` nor `IsOngoing` SHALL be a column — both are derived at read time (`IsOngoing`
is simply whether the end date is null). A V1 project holds no child collections; budget and delivered actuals are
not stored.

#### Scenario: Delayed and ongoing are not columns

- **WHEN** the Projects table is created
- **THEN** it has no `IsDelayed` and no `IsOngoing` column — both values are computed on read
