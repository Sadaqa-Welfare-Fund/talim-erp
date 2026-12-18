# role-management Specification

## Purpose
Authoring roles inside the app rather than sourcing them only from the external identity provider, and keeping an
app-created role and a mirrored role of the same key from becoming two rows.

## Requirements

### Requirement: Create a role in the app

The system SHALL expose `POST /api/identity/roles` that creates a `Role` authored in the app, so the role catalog is
no longer sourced only from the external IdP. The endpoint SHALL be gated by an `srm`-style permission. The role key
SHALL be normalized (trimmed, lower-cased) and SHALL be unique.

#### Scenario: New role created

- **WHEN** an authorized caller creates a role with a new key
- **THEN** a `Role` record is persisted with the normalized key
- **AND** the endpoint returns the created role

#### Scenario: Duplicate key rejected

- **WHEN** an authorized caller creates a role whose normalized key already exists
- **THEN** the request is rejected as a conflict
- **AND** no duplicate role is created

#### Scenario: Blank key rejected

- **WHEN** a caller submits a blank or whitespace-only key
- **THEN** the request is rejected as invalid

#### Scenario: Caller lacks permission

- **WHEN** a caller without the required `srm` permission calls the endpoint
- **THEN** the request is rejected as forbidden

### Requirement: App-created roles coexist with mirrored roles

While the external role-mirroring job still runs, in-app role creation SHALL share the same `Role` key uniqueness so
that an app-created role and a mirrored role with the same key never produce duplicate rows.

#### Scenario: Same key from both sources does not duplicate

- **WHEN** a role key exists that both the mirroring job and in-app creation would produce
- **THEN** only one `Role` row exists for that key
