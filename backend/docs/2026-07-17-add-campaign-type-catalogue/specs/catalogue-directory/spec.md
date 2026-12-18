## MODIFIED Requirements

### Requirement: Aggregated catalogue directory

The system SHALL expose a single read endpoint that returns SRM catalogues as a map of
`key → list of { id, name }`, requiring the `srm.access` permission. Database-backed catalogues (country,
language, program area, partner type, red flag, campaign type) SHALL be sourced from their tables — `id` is the
row's Guid (as a string) and `name` is the row's name. The remaining catalogues (risk level, partner status,
program-area role, due-diligence status, contact type, contact status, contact channel) SHALL be sourced from
their `SmartEnum`s — `id` is the SmartEnum code (the value the commands accept) and `name` is its display label.

Campaign type is database-backed and SHALL be sourced from the CampaignTypes table (active rows only), unlike a
campaign's status, which is a code-defined `SmartEnum`.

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
- **THEN** each `country`, `language`, `programArea`, `partnerType`, `redFlag`, and `campaignType` item's `id` is the row's Guid and its `name` is the row's name

#### Scenario: The campaign type catalogue is offered from the database

- **WHEN** an authorized user requests the catalogue directory
- **THEN** the response carries `campaignType`, listing the active CampaignTypes rows with their ids and names

#### Scenario: Only active database rows are offered

- **WHEN** a database-backed catalogue has inactive rows
- **THEN** those rows are excluded from the directory response

#### Scenario: Requesting only the campaign type catalogue queries no other

- **WHEN** the directory is requested for `campaignType`
- **THEN** only that key is present, and no other catalogue's table is read

#### Scenario: An unknown type is rejected

- **WHEN** the directory is requested with a type that names no catalogue
- **THEN** the request is rejected with a validation error naming the offending value, and no partial response
  is returned
