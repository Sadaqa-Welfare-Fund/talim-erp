## ADDED Requirements

### Requirement: Assessment criteria belong to exactly one partner type

An assessment criterion SHALL reference exactly one partner type, and that reference SHALL be required at
creation and immutable thereafter. Criteria are the per-type evaluation instrument: a partner of a given type
is assessed against the criteria of that type and no others. The system SHALL reject creation under a partner
type that does not exist, and SHALL NOT expose any operation that moves a criterion to a different partner
type.

#### Scenario: Criterion created under an existing partner type

- **WHEN** an authorized user creates a criterion under an existing partner type
- **THEN** the system persists it with that partner type's id

#### Scenario: Creation under an unknown partner type rejected

- **WHEN** an authorized user creates a criterion under a partner type id that does not exist
- **THEN** the system rejects the request with a validation error and creates nothing

#### Scenario: Parent partner type cannot be changed

- **WHEN** an authorized user updates an existing criterion
- **THEN** the system applies only the name and active state, and the criterion's partner type is unchanged

### Requirement: Create assessment criteria (bulk, under a partner type)

The system SHALL allow an authorized user to create one or more assessment criteria for a single partner type
in one request, addressing the partner type in the route and submitting a list of items each carrying a name.
Each created criterion SHALL default to active. The request SHALL be persisted in a single transaction.
Creation SHALL require the `srm:catalogues.manage` permission and respond `201 Created` with no body.

#### Scenario: Create multiple new criteria

- **WHEN** an authorized user submits `["Communication", "Distribution"]` under a partner type where neither
  name exists
- **THEN** the system persists both as active under that partner type and responds 201 with no body

#### Scenario: Missing name rejected

- **WHEN** any item in the request omits its name
- **THEN** the system rejects the whole request with a validation error and creates nothing

#### Scenario: Name over the maximum length rejected

- **WHEN** any item carries a name longer than the catalogue's maximum name length
- **THEN** the system rejects the whole request with a validation error and creates nothing

#### Scenario: Unauthorized create rejected

- **WHEN** a user without `srm:catalogues.manage` attempts to create criteria
- **THEN** the system denies the request

### Requirement: Criterion names are unique within their partner type

A criterion's name SHALL be unique (case-insensitive) among the criteria of the same partner type, and SHALL
NOT be constrained across partner types. Two partner types may each carry a criterion of the same name; they
are distinct records that are rated independently. On bulk create, names already present under that partner
type and duplicates within the request SHALL be skipped, making the operation idempotent.

#### Scenario: Same name allowed under a different partner type

- **WHEN** an authorized user creates "Communication" under a partner type while another partner type already
  has a criterion named "Communication"
- **THEN** the system persists the new criterion as a separate record

#### Scenario: Existing names within the same partner type skipped

- **WHEN** the request includes a name that already exists under the same partner type (case-insensitive)
- **THEN** the system persists only the new names and leaves the existing records unchanged

#### Scenario: In-request duplicates skipped

- **WHEN** the request lists the same name twice
- **THEN** the system persists it once

#### Scenario: Update to a conflicting name rejected

- **WHEN** an authorized user renames a criterion to a name already used by another criterion of the same
  partner type
- **THEN** the system rejects the request with a validation error and changes nothing

### Requirement: Update assessment criterion

The system SHALL allow an authorized user to update a criterion's name and active state in a single
full-replace operation addressed by the criterion's own id, requiring `srm:catalogues.manage`.

#### Scenario: Successful update

- **WHEN** an authorized user updates an existing criterion's name and active state
- **THEN** the system persists the new values and stamps the modification audit metadata

#### Scenario: Update of a non-existent criterion

- **WHEN** an authorized user attempts to update a criterion id that does not exist
- **THEN** the system returns a not-found result

### Requirement: Retire and restore assessment criterion

The system SHALL allow toggling a criterion's active state so a retired criterion stays on record for
historical reference without being offered for new assessments. The system SHALL NOT offer any operation that
deletes a criterion, so that a rating recorded against a criterion always resolves to it.

#### Scenario: Retire a criterion

- **WHEN** an authorized user sets an active criterion to inactive
- **THEN** the system persists `IsActive = false` and retains the record

#### Scenario: Restore a criterion

- **WHEN** an authorized user sets an inactive criterion to active
- **THEN** the system persists `IsActive = true`

#### Scenario: No delete operation is exposed

- **WHEN** the assessment criteria API surface is inspected
- **THEN** it offers create, get, list and update only, and no delete

### Requirement: Get assessment criterion by id

The system SHALL return a single assessment criterion by its own id, without requiring its partner type in
the route, requiring `srm:catalogues.read`.

#### Scenario: Criterion found

- **WHEN** an authorized user requests an existing criterion id
- **THEN** the system returns its id, partner type id, name, active state, and audit metadata

#### Scenario: Criterion not found

- **WHEN** an authorized user requests a criterion id that does not exist
- **THEN** the system returns a not-found result

### Requirement: List assessment criteria

The system SHALL return assessment criteria ordered by name, requiring `srm:catalogues.read`, with optional
filtering by partner type and by active state. Unfiltered, the list SHALL span every partner type and SHALL
carry each criterion's partner type id, so that a caller can group the result by partner type. Retired
criteria SHALL be included unless the caller filters to active only, so an administrative caller can see and
restore them.

#### Scenario: List across all partner types

- **WHEN** an authorized user requests the list without filters
- **THEN** the system returns the criteria of every partner type, each carrying its partner type id, ordered
  by name

#### Scenario: Filter by partner type

- **WHEN** an authorized user requests the list filtered to one partner type
- **THEN** the system returns only that partner type's criteria

#### Scenario: Filter by active state

- **WHEN** an authorized user requests the list filtered to active only
- **THEN** the system returns only criteria with `IsActive = true`

#### Scenario: Retired criteria included by default

- **WHEN** an authorized user requests the list without an active-state filter and retired criteria exist
- **THEN** the returned criteria include the retired ones with `IsActive = false`

### Requirement: Assessment criteria are absent from the catalogue directory

The aggregated catalogue directory SHALL NOT offer an `assessmentCriterion` entry. That surface returns flat
`{ id, name }` picker entries with no partner-type scope, and criteria are read against a partner type rather
than chosen from a directory. Criteria SHALL be read only through the assessment criteria endpoints.

#### Scenario: Directory omits assessment criteria

- **WHEN** an authorized user requests the aggregated catalogue directory without narrowing types
- **THEN** the response contains no `assessmentCriterion` key
