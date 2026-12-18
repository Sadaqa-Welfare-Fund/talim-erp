## ADDED Requirements

### Requirement: Create campaign types (bulk)

The system SHALL allow an authorized user to create one or more campaign types in a single request by
submitting a list of items, each carrying a name. Each created campaign type SHALL default to active. Names
already present (case-insensitive) and duplicates within the request SHALL be skipped, so the operation is
idempotent. The request SHALL be persisted in a single transaction. Creation SHALL require the
`srm:catalogues.manage` permission and respond `201 Created` with no body.

#### Scenario: Create multiple new campaign types

- **WHEN** an authorized user submits `["Fundraising", "Emergency Relief"]`, none of which exist
- **THEN** the system persists both as active and responds 201 with no body

#### Scenario: Existing names skipped

- **WHEN** the list includes a name that already exists (case-insensitive)
- **THEN** the system persists only the new names and leaves existing records unchanged

#### Scenario: Missing name rejected

- **WHEN** any item omits its name
- **THEN** the system rejects the whole request with a validation error and creates nothing

#### Scenario: Unauthorized create rejected

- **WHEN** a user without `srm:catalogues.manage` attempts to create campaign types
- **THEN** the system denies the request

### Requirement: Update campaign type

The system SHALL allow an authorized user to update a campaign type's name and active state in a single
full-replace operation, requiring `srm:catalogues.manage`. The name SHALL remain unique (case-insensitive).

#### Scenario: Successful update

- **WHEN** an authorized user updates an existing campaign type's name and active state
- **THEN** the system persists the new values and stamps the modification audit metadata

#### Scenario: Update to a conflicting name rejected

- **WHEN** an authorized user changes a campaign type's name to one already used by another
- **THEN** the system rejects the request with a validation error and changes nothing

#### Scenario: Update of a non-existent campaign type

- **WHEN** an authorized user attempts to update a campaign type id that does not exist
- **THEN** the system returns a not-found result

### Requirement: Deactivate and reactivate campaign type

The system SHALL allow toggling a campaign type's active state so retired types remain for historical reference
without being offered for new selections.

#### Scenario: Deactivate a campaign type

- **WHEN** an authorized user sets an active campaign type to inactive
- **THEN** the system persists `IsActive = false` and retains the record

#### Scenario: Reactivate a campaign type

- **WHEN** an authorized user sets an inactive campaign type to active
- **THEN** the system persists `IsActive = true`

### Requirement: Get campaign type by id

The system SHALL return a single campaign type by id, requiring `srm:catalogues.read`.

#### Scenario: Campaign type found

- **WHEN** an authorized user requests an existing campaign type id
- **THEN** the system returns its id, name, active state, and audit metadata

#### Scenario: Campaign type not found

- **WHEN** an authorized user requests a campaign type id that does not exist
- **THEN** the system returns a not-found result

### Requirement: List campaign types

The system SHALL return the campaign types in the catalogue, requiring `srm:catalogues.read`, with optional
filtering by active state, ordered by name.

#### Scenario: List all campaign types

- **WHEN** an authorized user requests the list without filters
- **THEN** the system returns all campaign types ordered by name

#### Scenario: Filter by active state

- **WHEN** an authorized user requests the list filtered to active only
- **THEN** the system returns only campaign types with `IsActive = true`

### Requirement: Campaign type appears in the catalogue directory

The aggregated catalogue directory SHALL source its `campaignType` entries from the CampaignTypes table
(active rows), each as `{ id, name }`, rather than from a `SmartEnum`.

#### Scenario: Directory campaignType from the database

- **WHEN** an authorized user requests the catalogue directory
- **THEN** the `campaignType` entries reflect the current active CampaignTypes rows with their ids and names
