## ADDED Requirements

### Requirement: Update partner

The system SHALL update an existing partner through `PUT /api/partners/{id}`, gated by
`srm:partners.manage`, performing a **full replace of the editable profile**: name, website, email,
phone, address, partner type, risk level, recommendation summary, the program-area lists
(`recommendedFor`, `cautionFor`, `avoidFor`), countries, languages, program areas, red flags and bank
accounts. Any editable field omitted from the request SHALL be cleared (full-replace semantics; the
edit form round-trips the complete current state). Email and phone, when provided, MUST be valid;
catalogue-typed values MUST belong to their closed catalogue; the request carries bare codes.

The update SHALL NOT mutate the lifecycle and governance fields — `status`, `dueDiligenceStatus`,
`mouSigned`, `approvedForNewProjects` and `primaryContactId` — which retain their dedicated channels.
The `Partner` aggregate SHALL own an `Update` method that applies the profile in full and re-enforces
the "one official bank account" invariant. On success the endpoint returns `200` with the updated
partner in the same shape as get-by-id.

#### Scenario: Successful full-replace update

- **WHEN** a user with `srm:partners.manage` sends `PUT /api/partners/{id}` for an existing partner with a valid body
- **THEN** the partner's editable profile is replaced with the request values and the endpoint returns `200` with the updated partner

#### Scenario: Omitted editable field is cleared

- **WHEN** the request omits an optional editable field that currently has a value (e.g. `website` or the whole `address`)
- **THEN** that field is cleared on the persisted partner (full-replace, not partial-merge)

#### Scenario: Lifecycle and governance fields are untouched

- **WHEN** a partner that is `Active` and `approvedForNewProjects` is updated
- **THEN** its `status`, `dueDiligenceStatus`, `mouSigned`, `approvedForNewProjects` and `primaryContactId` are unchanged, regardless of any such values present in the request body

#### Scenario: Invalid email is rejected

- **WHEN** the update body includes an `email` in an invalid format
- **THEN** the system rejects it with `400` and a validation error identifying the `email` field, and the partner is not modified

#### Scenario: Catalogue value outside the catalogue is rejected

- **WHEN** the update body includes a `riskLevel`, program-area list item, country, language or red flag that is not in its catalogue
- **THEN** the system rejects it with `400` and the partner is not modified

#### Scenario: One official bank account after update

- **WHEN** the update body supplies bank accounts with more than one marked official, or one official account replacing an existing one
- **THEN** the persisted partner has at most one official account

#### Scenario: Missing name is rejected

- **WHEN** the update body has an empty or blank `name`
- **THEN** the system rejects it with `400` and a validation error on the `name` field

#### Scenario: Non-existent partner returns not found

- **WHEN** `PUT /api/partners/{id}` is called with an id that does not match any partner
- **THEN** the system responds `404` and nothing is persisted

#### Scenario: No permission

- **WHEN** a user without `srm:partners.manage` calls `PUT /api/partners/{id}`
- **THEN** the system responds `403` and the partner is not modified
