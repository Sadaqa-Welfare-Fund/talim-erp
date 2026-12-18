## MODIFIED Requirements

### Requirement: The project is stored in one table

The system SHALL persist a project as a single row in a `Projects` table, carrying its unique code, its program
`Year` (an `int`), title, type reference, campaign reference, partner reference, country reference, region, period,
priority, status, manager, description, currency reference, exchange rate, its optional delivery goals, an
`IsPaused` boolean (born false) for the health axis, and the pause-audit columns `PauseReason`, `PausedByUserId`
and `PausedOnUtc` (all nullable — set while paused, cleared on resume). Neither `IsDelayed` nor `IsOngoing` SHALL be
a column — both are derived at read time. A V1 project holds no child collections; budget and delivered actuals are
not stored (they are computed from Cost Breakdown and phases in later changes).

#### Scenario: A project round-trips whole

- **WHEN** a project is persisted and read back by id
- **THEN** every field it was stored with comes back equal, including its `Year`

### Requirement: The project code is unique, computed, and never reused

Each project SHALL carry a human-readable code `YEAR-CAMPAIGNTYPE-COUNTRY-NN` (e.g. `2026-RAM-YEM-01`), unique
across all projects, stamped at creation and never recomputed thereafter. `YEAR` is the project's stored `Year`
field (its program year, **not** the start date's year); `CAMPAIGNTYPE` is the campaign's type code; `COUNTRY` is
the country's code; `NN` is a zero-padded per-campaign sequence.

The sequence SHALL be a persisted per-campaign counter that only ever increments and is never derived from the
existing project rows, so that deleting a project **never** frees its number for reuse. A unique index on the
code SHALL be the final backstop.

#### Scenario: The code's year is the Year field

- **WHEN** a project is created with a `Year` that differs from its start date's year
- **THEN** the code's `YEAR` segment is the `Year` field, not the start year
