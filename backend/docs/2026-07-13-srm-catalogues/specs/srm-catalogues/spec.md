## ADDED Requirements

### Requirement: Catalogues expose a stable code and a display name

Every SRM catalogue (Country, Language, PartnerType, RiskLevel, ProgramArea, RedFlag, PartnerStatus, DueDiligenceStatus) SHALL expose a stable `Code` (its SmartEnum name — the value persisted, validated, and serialised) and a human `DisplayName`, through a shared `ICatalogue` contract. Adding a display name SHALL NOT change the persisted/serialised code.

#### Scenario: Code is unchanged, name is added

- **WHEN** a catalogue value is serialised or persisted
- **THEN** it uses its `Code` (unchanged from before), and its `DisplayName` is available for display

#### Scenario: Every catalogue implements the contract

- **WHEN** the catalogue registry enumerates a catalogue
- **THEN** each member yields a `Code` and a `DisplayName`

### Requirement: Country and Language are shared reference data

`Country` and `Language` SHALL live in SharedKernel so shared types (the `Address` value object) can depend on them, and SHALL keep their existing members and codes. Their `.Name` SHALL remain the ISO code.

#### Scenario: Shared VO uses the Country catalogue

- **WHEN** the `Address` value object references a country
- **THEN** it uses the shared `Country` catalogue type, not a free string

### Requirement: Address country is constrained to the Country catalogue

`Address.Country` SHALL be the `Country` catalogue rather than a free string. Persistence SHALL be unchanged — the country column continues to store the `Country` code — with no schema migration. Creating an address with a country outside the catalogue SHALL be rejected.

#### Scenario: A valid catalogue country is accepted

- **WHEN** an address is created with a country in the catalogue (e.g. `KE`)
- **THEN** the address is created and the stored value is the code `KE`

#### Scenario: An unknown country is rejected

- **WHEN** an address is created with a country that is not a known `Country`
- **THEN** the operation is rejected rather than storing a free-form value

### Requirement: A single endpoint returns all catalogues

The system SHALL expose `GET /api/srm/catalogues` (gated by `srm.access`) returning every catalogue as a map of catalogue key to a list of `{ code, name }` entries, driven by a registry so adding a catalogue is a single registration. The data SHALL come from the SmartEnum catalogues (no database).

#### Scenario: All catalogues are returned with codes and names

- **WHEN** a caller with `srm.access` requests the catalogues
- **THEN** the response contains each catalogue keyed by name, each entry carrying its `code` and `name`

#### Scenario: Partner responses stay code-only

- **WHEN** a partner is returned
- **THEN** its `countries`, `languages`, and `address.country` are still codes, and callers resolve display names via the catalogues endpoint
