## MODIFIED Requirements

### Requirement: Aggregated catalogue directory

The system SHALL expose a single read endpoint that returns SRM catalogues as a map of
`key → list of { id, name }`, requiring the `srm.access` permission. Database-backed catalogues (country,
language, program area, partner type, red flag, campaign type) SHALL be sourced from their tables — `id` is the
row's Guid (as a string) and `name` is the row's name. The remaining catalogues (risk level, partner status,
program-area role, due-diligence status, contact type, contact channel, campaign status) SHALL be sourced from
their `SmartEnum`s — `id` is the SmartEnum code (the value the commands accept) and `name` is its display label.

Contact activeness SHALL NOT appear in the directory. It is a two-state boolean, not a closed set with a lookup:
a `contactStatus` key SHALL NOT be offered, and the frontend presents activeness as a toggle rather than a
dropdown sourced from this endpoint.

Campaign status is SmartEnum-sourced and SHALL NOT have a table — it is a closed, code-defined lifecycle, unlike
the campaign's type, which points at the database-backed CampaignTypes catalogue.

The endpoint SHALL accept an optional `types` parameter naming the catalogues to return. Its values SHALL be the
**response keys themselves** — a caller never translates between what it asks for and what it reads. Omitting
`types` SHALL return every catalogue.

An unrequested catalogue's key SHALL be absent from the response — not present-and-empty. An unknown type SHALL be
rejected with a validation error naming it.

#### Scenario: SmartEnum catalogue items carry the code as id

- **WHEN** an authorized user requests the catalogue directory
- **THEN** each `riskLevel`, `partnerStatus`, `dueDiligenceStatus`, `contactType`, `contactChannel`, and
  `campaignStatus` item's `id` is the SmartEnum code and its `name` is the display label

#### Scenario: Contact activeness is not a catalogue

- **WHEN** an authorized user requests the catalogue directory, with or without a `types` filter
- **THEN** the response carries no `contactStatus` key, and naming `contactStatus` in `types` is rejected as an
  unknown type

#### Scenario: The campaign status catalogue is offered

- **WHEN** an authorized user requests the catalogue directory
- **THEN** the response carries `campaignStatus`, listing every member of the `CampaignStatus` SmartEnum

#### Scenario: The campaign status catalogue is served without a query

- **WHEN** the directory is requested for `campaignStatus`
- **THEN** the response is produced without reading any table, the members being defined in code

#### Scenario: An unknown type is rejected

- **WHEN** the directory is requested with a type that names no catalogue
- **THEN** the request is rejected with a validation error naming the offending value, and no partial response
