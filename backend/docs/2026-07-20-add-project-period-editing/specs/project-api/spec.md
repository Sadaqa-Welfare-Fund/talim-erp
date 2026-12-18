## MODIFIED Requirements

### Requirement: Creating a project accepts the core and computes the code

A create SHALL require a title, a project type id, a campaign id, a partner id, a country id, a start date, a
program `Year`, a required **`isOngoing`** flag, a priority, a currency id and an exchange rate. `isOngoing` and the
**end date** SHALL agree, exactly one of them: when `isOngoing` is true the end date SHALL be absent; when
`isOngoing` is false the end date SHALL be present. The `Year` SHALL be validated (`2025 ≤ Year ≤ currentYear + 10`).
A create SHALL accept an optional region, description, manager id, and the optional delivery goals. A create SHALL
NOT accept a status — a project is born Draft.

The referenced type, campaign, partner, country and currency ids SHALL be verified to exist in the handler,
reporting the first that fails as a validation error naming the field. When an end date is supplied it SHALL NOT be
earlier than the start date. `isOngoing` is a validation-only field — it is not persisted, and on reads the ongoing
state is computed from the end date. The code SHALL be generated server-side from the `Year`, campaign type,
country and sequence, and SHALL NOT be accepted from the client.

#### Scenario: An ongoing create omits the end date

- **WHEN** a create is posted with `isOngoing` true and no end date
- **THEN** the project is created as ongoing, with a start and no end

#### Scenario: A fixed-term create requires the end date

- **WHEN** a create is posted with `isOngoing` false and no end date
- **THEN** the request is rejected with a validation error and nothing is persisted

#### Scenario: A contradictory create is rejected

- **WHEN** a create is posted with `isOngoing` true and an end date
- **THEN** the request is rejected with a validation error and nothing is persisted

### Requirement: Editing a project replaces its editable details

The system SHALL expose a full-replace edit (`PUT /api/projects/{id}`) over a project's editable slice: its title
(required), priority, the partner, the delivery goals, the optional region/description/manager, and — added here —
the **whole period**: a required **start date**, a required **`isOngoing`** flag, and an **end date** governed by
the same exclusive-or rule as create (`isOngoing` true ⇒ no end date; false ⇒ an end date is required; a present
end SHALL NOT precede the start). The edit MAY therefore shift the start, and extend, shorten, set, or drop the end
(by going ongoing). The edit SHALL require `srm:projects.manage` and return the whole project.

Editing the period is safe because the code takes its year from the `Year` field, not the start date. The edit
SHALL NOT accept a code, a status, the `Year`, the other code-feeding references (campaign, country, type), or the
money context (currency/rate) — those remain create-only until the deferred code-regeneration and money editors.

#### Scenario: The edit changes the start and end dates

- **WHEN** the edit is posted with `isOngoing` false, a new start and a new end on or after it
- **THEN** the project's start and end become those values

#### Scenario: The edit makes a project ongoing

- **WHEN** the edit is posted with `isOngoing` true and no end date
- **THEN** the project becomes ongoing (its end cleared), keeping the supplied start

#### Scenario: The edit cannot change the Year

- **WHEN** the edit body includes a `Year`
- **THEN** it is ignored — the `Year` is not part of the editable slice

#### Scenario: A contradictory edit is rejected

- **WHEN** the edit is posted with `isOngoing` false and no end date (or `isOngoing` true with an end date)
- **THEN** the request is rejected with a validation error and nothing changes

## ADDED Requirements

### Requirement: A project read exposes a computed ongoing indicator

Every read of a project SHALL expose a computed `isOngoing` boolean, equal to whether the project has no end date
(`endDate is null`). It SHALL NOT be a stored field. The value SHALL appear on both the single-project read and the
list rows.

#### Scenario: An ongoing project reports isOngoing true

- **WHEN** a project with no end date is read
- **THEN** the response carries `isOngoing` true

#### Scenario: A fixed-term project reports isOngoing false

- **WHEN** a project with an end date is read
- **THEN** the response carries `isOngoing` false
