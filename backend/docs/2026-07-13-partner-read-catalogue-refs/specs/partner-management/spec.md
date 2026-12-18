## ADDED Requirements

### Requirement: Partner reads expand catalogue fields to code and name

Partner read responses (get-by-id and list) SHALL emit every catalogue-typed field as a `{ code, name }` object rather than a bare code: single-valued fields (`partnerType`, `status`, `riskLevel`, `dueDiligenceStatus`, `address.country`) as one object (nullable where the value is optional), and multi-valued fields (`countries`, `languages`, `programAreas`, `recommendedFor`, `cautionFor`, `avoidFor`, `redFlags`) as a list of such objects. The `name` SHALL be the catalogue's display name. Non-catalogue fields — including bank-account `currency` (a free value) — SHALL remain unchanged. The write/request side SHALL keep accepting bare codes.

#### Scenario: Single catalogue field carries code and name

- **WHEN** a partner with `partnerType` Ngo is read
- **THEN** the response's `partnerType` is `{ "code": "Ngo", "name": "NGO" }`

#### Scenario: List catalogue field carries code and name per item

- **WHEN** a partner with `countries` `["KE", "SO"]` is read
- **THEN** the response's `countries` is `[{ "code": "KE", "name": "Kenya" }, { "code": "SO", "name": "Somalia" }]`

#### Scenario: Address country carries code and name

- **WHEN** a partner with an address is read
- **THEN** `address.country` is a `{ code, name }` object (e.g. `{ "code": "AU", "name": "Australia" }`)

#### Scenario: Optional catalogue field is null when absent

- **WHEN** a partner has no `riskLevel`
- **THEN** the response's `riskLevel` is null (not an object)

#### Scenario: Non-catalogue fields are unchanged

- **WHEN** a partner with bank accounts is read
- **THEN** each bank account's `currency` is still a plain string, and `name`/`email`/`phone`/`website` are unchanged

#### Scenario: The write side still takes codes

- **WHEN** a partner is created or its catalogue fields are provided
- **THEN** the request carries bare codes (e.g. `"KE"`, `"AU"`), unaffected by the expanded read shape
