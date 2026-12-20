## MODIFIED Requirements

### Requirement: Aggregated catalogue directory

The system SHALL expose a single read endpoint that returns SRM catalogues as a map of
`key → list of { id, name }`, requiring the `srm.access` permission. Database-backed catalogues (country,
language, program area, partner type, red flag, campaign type, project type, currency, task type, tag,
**document type**) SHALL be sourced from their tables — `id` is the row's Guid (as a string) and `name` is the
row's name. The remaining catalogues (risk level, partner status, program-area role, due-diligence status,
contact type, contact channel, campaign status, project status, project priority, task status, task priority)
SHALL be sourced from their `SmartEnum`s — `id` is the SmartEnum code (the value the commands accept) and `name`
is its display label.

Every database-backed catalogue SHALL be served **active rows only**. The directory populates selects, and
offering a retired row would invite a caller to file new data against it.

A catalogue that a form needs in order to be filled in SHALL appear here, not only on its own admin endpoint.
The two surfaces carry different permissions — this one is `srm.access`, which every SRM user holds, while the
per-catalogue endpoints are `srm:catalogues.read`, which is administrative. A catalogue reachable only through
the second is a catalogue an ordinary user cannot populate a select from, which makes the feature that needs it
unusable for them. Document type is required to upload a document, so it belongs here.

Contact activeness is not a catalogue — it is a two-state boolean with no lookup (the contact two-axis change), so
no `contactStatus` key is offered. Project status and project priority are SmartEnum-sourced and SHALL NOT have a
table — they are a closed code-defined lifecycle and an ordered scale, unlike a project's type and currency, which
point at database-backed catalogues.

The endpoint SHALL accept an optional `types` parameter naming the catalogues to return; its values SHALL be the
response keys themselves; omitting it SHALL return every catalogue. An unrequested catalogue's key SHALL be
absent from the response, and SHALL NOT be queried. An unknown type SHALL be rejected with a validation error
naming it.

#### Scenario: SmartEnum catalogue items carry the code as id

- **WHEN** an authorized user requests the catalogue directory
- **THEN** each `projectStatus` and `projectPriority` item's `id` is the SmartEnum code and its `name` is the
  display label

#### Scenario: The project catalogues are offered

- **WHEN** an authorized user requests the catalogue directory
- **THEN** the response carries `projectStatus` (every member of the project lifecycle) and `projectPriority`
  (the ordered priority scale)

#### Scenario: Document type is offered

- **WHEN** an authorized user requests the catalogue directory
- **THEN** the response carries `documentType`, each item's `id` being the catalogue row's Guid and its `name`
  the row's name

#### Scenario: A retired document type is not offered for selection

- **WHEN** a document type is deactivated and the catalogue directory is requested
- **THEN** it is absent from `documentType`, while documents already filed under it still read back naming it

#### Scenario: Document type can be requested on its own

- **WHEN** an authorized user requests the directory narrowed to `documentType`
- **THEN** only that key is returned, and no other catalogue is queried
