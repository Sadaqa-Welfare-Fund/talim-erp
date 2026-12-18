## MODIFIED Requirements

### Requirement: The period is two indexed date columns

The project's period SHALL be stored as two scalar UTC columns for date-range querying — not a JSON document. The
start column SHALL be required (it anchors the code's year); the **end column SHALL be nullable** — a project with
no end is ongoing. When both are present the start SHALL NOT be after the end.

#### Scenario: The period is queryable by date

- **WHEN** projects are filtered by date
- **THEN** the predicate reads the period's start and end columns directly

#### Scenario: An ongoing project stores no end

- **WHEN** a project is created without an end date
- **THEN** its end column is null and it reads back as ongoing
