## ADDED Requirements

### Requirement: Create partner

The system SHALL allow creating a partner with a required name and optional contact, address, classification and assessment data. Email and phone, when provided, MUST be valid. The newly created partner MUST start with a default status and not approved for new projects.

#### Scenario: Creation with minimal data

- **WHEN** a user with the `srm:partners.manage` permission sends `POST /api/partners` with only `name`
- **THEN** the system creates the partner, returns `201 Created` with the generated `id` and the `Location` header pointing to the resource

#### Scenario: Creation with an invalid email

- **WHEN** the request includes an `email` in an invalid format
- **THEN** the system rejects it with `400` and a validation error identifying the `email` field, and no partner is persisted

#### Scenario: Missing name

- **WHEN** the request does not provide `name` (empty or blank)
- **THEN** the system rejects it with `400` and a validation error on the `name` field

#### Scenario: No permission

- **WHEN** a user without the `srm:partners.manage` permission calls `POST /api/partners`
- **THEN** the system responds `403` and does not create the partner

### Requirement: Get partner by id

The system SHALL return a partner's full data from its id, including contact, address, assessment profile and bank accounts.

#### Scenario: Existing partner

- **WHEN** a user with the `srm:partners.read` permission calls `GET /api/partners/{id}` with an existing id
- **THEN** the system responds `200` with the partner's data

#### Scenario: Non-existent partner

- **WHEN** the provided id does not match any partner
- **THEN** the system responds `404`

### Requirement: List partners

The system SHALL list partners in a paged fashion, with a total record count, allowing filtering by search text and by status.

#### Scenario: Paged listing

- **WHEN** a user with the `srm:partners.read` permission calls `GET /api/partners?pageNumber=1&pageSize=20`
- **THEN** the system responds `200` with the partners page and the total record count matching the filter

#### Scenario: Filter by status

- **WHEN** the listing includes a `status` filter
- **THEN** the result contains only partners in that status, and the total reflects only the filtered records

### Requirement: Partner assessment profile

The system SHALL record, per partner, the risk level, the due diligence status, whether the MOU was signed, whether it is approved for new projects, a recommendation summary and lists of recommended, caution and avoid program areas, plus red flags. These lists MUST contain only values from closed catalogues.

#### Scenario: Recommendation areas

- **WHEN** a partner is created or updated with `recommendedFor`, `cautionFor` or `avoidFor`
- **THEN** each value MUST belong to the program-area catalogue, and values outside the catalogue are rejected with `400`

#### Scenario: Approval gate

- **WHEN** a partner is queried
- **THEN** the `approvedForNewProjects` field reflects that partner's current approval-gate state

### Requirement: Partner bank accounts

The system SHALL allow associating bank accounts with a partner. At most one account MUST be marked as official (the one designated in the MOU).

#### Scenario: A single official account

- **WHEN** a bank account is marked as official while another official account already exists on the same partner
- **THEN** the system ensures only the new one stays official (the previous one stops being official) OR rejects the operation, never leaving two official accounts at once
