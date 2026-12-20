## MODIFIED Requirements

### Requirement: Create partner

The system SHALL allow creating a partner with a required name, a required classification (`partnerType`),
required contact (`email`, `phone`) and a required `address`. Email and phone MUST be valid; the address
MUST carry its core fields (line 1, city, state, postal code, country). Optional data — `website`,
`riskLevel`, `recommendationSummary`, the program-area/country/language lists and bank accounts — MAY be
omitted. The create request MAY carry a `status` limited to `Draft` or `Active`, defaulting to `Draft` when
omitted; any other status value is rejected. A newly created partner is not approved for new projects.

#### Scenario: Creation with the required core

- **WHEN** a user with the `srm:partners.manage` permission sends `POST /api/partners` with `name`, `partnerType`, `email`, `phone` and a complete `address`
- **THEN** the system creates the partner and returns `201 Created` with the generated `id` and the `Location` header

#### Scenario: Missing a required core field is rejected

- **WHEN** the request omits `partnerType`, `email`, `phone`, or any core address field
- **THEN** the system rejects it with `400`, identifying the missing field, and no partner is persisted

#### Scenario: Creation with an invalid email

- **WHEN** the request includes an `email` in an invalid format
- **THEN** the system rejects it with `400` and a validation error identifying the `email` field, and no partner is persisted

#### Scenario: Missing name

- **WHEN** the request does not provide `name` (empty or blank)
- **THEN** the system rejects it with `400` and a validation error on the `name` field

#### Scenario: Default status is Draft

- **WHEN** the request omits `status`
- **THEN** the partner is created with status `Draft`

#### Scenario: Status can be chosen as Active at create

- **WHEN** the request sends `status` = `Active`
- **THEN** the partner is created with status `Active`

#### Scenario: A non-birth status is rejected at create

- **WHEN** the request sends `status` = `Suspended` or `Archived`
- **THEN** the system rejects it with `400` and no partner is persisted

#### Scenario: No permission

- **WHEN** a user without the `srm:partners.manage` permission calls `POST /api/partners`
- **THEN** the system responds `403` and does not create the partner

### Requirement: Partner status transitions

The system SHALL change a partner's status after creation only through a dedicated endpoint
`PUT /api/partners/{id}/status`, taking the target `PartnerStatus` name, gated by `srm:partners.manage`.
The `Partner` aggregate SHALL own guarded transition methods (`Activate`, `Suspend`, `Archive`, `Restore`)
that enforce the legal state machine and reject an illegal transition. At creation the status MAY be chosen
as `Draft` or `Active` (default `Draft`); no other value is a legal birth state. Status SHALL NOT be
settable through update.

The legal transitions are:
- `Activate`: `Draft` or `Suspended` → `Active`
- `Suspend`: `Active` → `Suspended`
- `Archive`: `Draft`, `Active`, or `Suspended` → `Archived`
- `Restore`: `Archived` → `Active`

#### Scenario: A legal transition succeeds

- **WHEN** a caller with `srm:partners.manage` requests a status change that is legal from the partner's current status (e.g. `Draft` → `Active`)
- **THEN** the partner's status is updated and the endpoint returns the updated partner

#### Scenario: An illegal transition is rejected

- **WHEN** a caller requests a status change that is not legal from the current status (e.g. `Suspend` a `Draft` partner)
- **THEN** the request is rejected with a validation problem and the status is unchanged

#### Scenario: An unknown status is rejected

- **WHEN** the requested target status is not a valid `PartnerStatus` name
- **THEN** the request is rejected with a validation problem

#### Scenario: A missing partner returns not found

- **WHEN** the status endpoint is called for an id that does not exist
- **THEN** the endpoint returns not found

#### Scenario: Status cannot be set through update

- **WHEN** a partner is updated via `PUT /api/partners/{id}`
- **THEN** its status is unchanged regardless of any status value in the request body
