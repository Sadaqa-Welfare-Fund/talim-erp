## MODIFIED Requirements

### Requirement: Aggregated catalogue directory

The system SHALL expose a single read endpoint that returns SRM catalogues as a map of
`key → list of { id, name }`, requiring the `srm.access` permission. Database-backed catalogues (country,
language, program area, partner type, red flag) SHALL be sourced from their tables — `id` is the row's Guid (as a
string) and `name` is the row's name. The remaining catalogues (risk level, partner status, program-area role,
due-diligence status, contact type, contact status, contact channel) SHALL be sourced from their `SmartEnum`s —
`id` is the SmartEnum code (the value the commands accept) and `name` is its display label.

Contact type, contact status and contact channel are SmartEnum-sourced and SHALL NOT have a table. They are
closed sets defined in code, unlike the contact's country and language references, which point at the
database-backed catalogues.

The endpoint SHALL accept an optional `types` parameter naming the catalogues to return. Its values SHALL be the
**response keys themselves** — a caller never translates between what it asks for and what it reads. Omitting
`types` SHALL return every catalogue.

A catalogue that was not requested SHALL NOT be queried. Narrowing the response is the means; not doing the work
is the point.

An unrequested catalogue's key SHALL be absent from the response — not present-and-empty. An empty list means
the catalogue has no items; an absent key means it was not asked for, and the two SHALL remain distinguishable.

An unknown type SHALL be rejected with a validation error naming it. It SHALL NOT be silently ignored: a
response quietly missing a key renders an empty select with no explanation.

#### Scenario: Database-backed catalogue items carry the row Guid as id

- **WHEN** an authorized user requests the catalogue directory
- **THEN** each `country`, `language`, `programArea`, `partnerType`, and `redFlag` item's `id` is the row's Guid and its `name` is the row's name

#### Scenario: SmartEnum catalogue items carry the code as id

- **WHEN** an authorized user requests the catalogue directory
- **THEN** each `riskLevel`, `partnerStatus`, `dueDiligenceStatus`, `contactType`, `contactStatus`, and `contactChannel` item's `id` is the SmartEnum code and its `name` is the display label

#### Scenario: The contact catalogues are offered

- **WHEN** an authorized user requests the catalogue directory
- **THEN** the response carries `contactType`, `contactStatus` and `contactChannel`, each listing every member
  of its SmartEnum

#### Scenario: A contact catalogue is served without a query

- **WHEN** the directory is requested for `contactType`, `contactStatus` or `contactChannel`
- **THEN** the response is produced without reading any table, the members being defined in code

#### Scenario: Only active database rows are offered

- **WHEN** a database-backed catalogue has inactive rows
- **THEN** those rows are excluded from the directory response

#### Scenario: Empty catalogue returns an empty list

- **WHEN** a database-backed catalogue table has no rows
- **THEN** its key is present with an empty list

#### Scenario: Omitting the types returns every catalogue

- **WHEN** the directory is requested with no `types`
- **THEN** every catalogue is returned, as before

#### Scenario: Requesting one catalogue returns only that one

- **WHEN** the directory is requested with a single type
- **THEN** only that key is present, and no other catalogue's key appears

#### Scenario: The requested type is the response key

- **WHEN** the directory is requested with a type
- **THEN** the response carries a key spelled exactly as the requested value

#### Scenario: An unrequested catalogue is not queried

- **WHEN** the directory is requested for one database-backed catalogue
- **THEN** the other database-backed catalogues are not read from their tables — the response is narrowed by
  not doing the work, not by discarding it afterwards

#### Scenario: An unknown type is rejected

- **WHEN** the directory is requested with a type that names no catalogue
- **THEN** the request is rejected with a validation error naming the offending value, and no partial response
  is returned

#### Scenario: Unauthorized request denied

- **WHEN** a user without `srm.access` requests the directory
- **THEN** the system denies the request
