## MODIFIED Requirements

### Requirement: Create partner

The system SHALL allow creating a partner from a required name, a required classification (`partnerType`) and a
required contact email, gated by `srm:partners.manage`. An email in an invalid format MUST be rejected. Every
other field — `phone`, `website`, `address`, `recommendationSummary`, the served program-area and country
lists, the program-area judgements and the bank accounts — MAY be omitted. A `phone`, when supplied, MUST be a
valid phone number.

The `address` is optional and PARTIAL. When any one of its six fields is supplied the address is present, and it
MUST carry its anchor: `addressLine1` and `addressCountryId`. `addressCityId` is OPTIONAL — a country with no
city is a legitimate partial address, the same rule the contacts module states for its own location. A city that
is not of the address country MUST be rejected. An address supplied without its anchor MUST be rejected naming
the missing field, rather than having its orphan parts discarded in silence.

The create request MAY carry a `status` limited to `Draft` or `Active`, defaulting to `Draft` when omitted;
any other status value is rejected. The request SHALL NOT carry `dueDiligenceStatus`: unknown members are
ignored, so a client sending one would have it discarded silently. A partner is born `DueDiligenceStatus`
`NotStarted`. A newly created partner is not approved for new projects and has no primary contact.

#### Scenario: Creation from the core alone

- **WHEN** a user with the `srm:partners.manage` permission sends `POST /api/partners` with only `name`, `partnerType` and `email`
- **THEN** the system creates the partner and returns `201 Created` with the generated `id` and the `Location` header

#### Scenario: Creation with the full profile

- **WHEN** the request also supplies a valid phone and a complete address
- **THEN** the partner is created carrying them

#### Scenario: Missing a required core field is rejected

- **WHEN** the request omits `partnerType` or `email`
- **THEN** the system rejects it with `400`, identifying the missing field, and no partner is persisted

#### Scenario: An absent phone and an absent address are accepted

- **WHEN** the request omits `phone` and every address field
- **THEN** the partner is created with no phone and no address, and neither absence is reported as a validation error

#### Scenario: A partial address with no city is accepted

- **WHEN** the request supplies `addressLine1` and `addressCountryId` and omits `addressCityId`
- **THEN** the partner is created with an address that has no city

#### Scenario: A city with no country is rejected

- **WHEN** the request supplies `addressCityId` or `addressLine1` and omits `addressCountryId`
- **THEN** the system rejects it with `400` naming `addressCountryId`, and no partner is persisted

#### Scenario: An address part with no anchor is rejected

- **WHEN** the request supplies only `addressPostalCode` or only `addressState`
- **THEN** the system rejects it with `400` naming `addressLine1` and `addressCountryId`, rather than silently reducing it to no address

#### Scenario: Creation with an invalid email

- **WHEN** the request includes an `email` in an invalid format
- **THEN** the system rejects it with `400` and a validation error identifying the `email` field, and no partner is persisted

#### Scenario: An invalid phone is rejected, an absent phone is not

- **WHEN** the request includes a `phone` in an invalid format
- **THEN** the system rejects it with `400` and a validation error identifying the `phone` field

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

#### Scenario: A due-diligence status sent to create is ignored

- **WHEN** the request carries `dueDiligenceStatus`
- **THEN** the member is ignored, the partner is created, and its due-diligence status is `NotStarted`

#### Scenario: No permission

- **WHEN** a user without the `srm:partners.manage` permission calls `POST /api/partners`
- **THEN** the system responds `403` and does not create the partner

### Requirement: Update partner

The system SHALL update an existing partner through `PUT /api/partners/{id}`, gated by `srm:partners.manage`,
performing a **full replace of the editable profile**. The required core is the same as at create — `name`,
`partnerTypeId` and `email` — and the address follows the same optional-and-partial rule. Any editable field
omitted from the request SHALL be cleared (full-replace semantics; the edit form round-trips the complete current
state). Without this, a partner created from its core alone could never be saved again.

The update SHALL NOT mutate the lifecycle and governance fields — `status`, `dueDiligenceStatus`, `mouSigned`,
`approvedForNewProjects` and `primaryContactId` — which retain their dedicated channels. A rename colliding with
another partner's name MUST be rejected (see *Partner name is unique*).

#### Scenario: A partner created from its core alone can be saved again

- **WHEN** a partner with no phone and no address is updated with a body that again omits both
- **THEN** the update succeeds and the persisted partner still has no phone and no address

#### Scenario: Clearing a phone and an address

- **WHEN** the update body omits `phone` and every address field for a partner that had them
- **THEN** both are cleared on the persisted partner

#### Scenario: Invalid email is rejected

- **WHEN** the update body includes an `email` in an invalid format
- **THEN** the system rejects it with `400` and a validation error identifying the `email` field, and the partner is not modified

#### Scenario: Missing name is rejected

- **WHEN** the update body has an empty or blank `name`
- **THEN** the system rejects it with `400` and a validation error on the `name` field

#### Scenario: Non-existent partner returns not found

- **WHEN** `PUT /api/partners/{id}` is called with an id that does not match any partner
- **THEN** the system responds `404` and nothing is persisted

## ADDED Requirements

### Requirement: Partner name is unique, case-insensitively

The system SHALL treat the partner name as a case-insensitively unique identifier. A partner SHALL NOT be
created, and SHALL NOT be renamed, to a name that differs from an existing partner's name only by letter case or
by surrounding whitespace. The rule SHALL be enforced by a unique database index on a stored computed column
holding `lower("Name")`, so that it holds when two writers each check before the other writes. The
application-level check exists to produce a validation error naming the field, and SHALL NOT be relied on as the
guarantee. A rename that keeps the partner's own name SHALL succeed.

#### Scenario: A duplicate name is rejected at create

- **WHEN** a caller with `srm:partners.manage` sends `POST /api/partners` with a name that differs from an existing partner's only by letter case
- **THEN** the system rejects it with `400` and a validation error identifying the `name` field, and no partner is persisted

#### Scenario: A name differing by surrounding whitespace is rejected

- **WHEN** the submitted name is an existing partner's name with leading or trailing whitespace
- **THEN** the system rejects it with `400` on the `name` field and no partner is persisted

#### Scenario: The name check runs before the catalogue references

- **WHEN** a create supplies both a duplicate name and a country id that does not exist
- **THEN** the response identifies the `name` field, and does not mention the country

#### Scenario: A rename onto a taken name is rejected

- **WHEN** `PUT /api/partners/{id}` sets a name that differs from another partner's only by letter case
- **THEN** the system rejects it with `400` on the `name` field and the partner is not modified

#### Scenario: Keeping its own name is not a duplicate

- **WHEN** `PUT /api/partners/{id}` is called with the name the partner already holds
- **THEN** the update succeeds

#### Scenario: The constraint holds without the check

- **WHEN** two partners are written directly with names differing only by letter case
- **THEN** the database rejects the second write

#### Scenario: Names that differ beyond case are accepted

- **WHEN** two partners are written with names that are not case variants of one another
- **THEN** both are persisted
