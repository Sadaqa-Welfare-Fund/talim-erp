# user-directory-mirror Specification

## Purpose
Reflecting the external identity provider's users into the local `Users` table, so the app has a row to reference
for audit stamping, role assignment and `/me` — and the fail-closed rules that hold while it does.

## Requirements

### Requirement: The sync job mirrors Keycloak users into the local table

The system SHALL reflect every Keycloak user into the local `Users` table on each sync run: for a subject with no
local row it SHALL create one; for an existing row it SHALL update the username, email, name, and active state from
Keycloak. The job SHALL remain idle (no directory call, no writes) while the identity provider is not linked, and a
sync failure SHALL be recorded without leaving partial writes.

#### Scenario: New Keycloak user is created locally

- **WHEN** the sync enumerates a Keycloak user whose subject has no local `Users` row
- **THEN** a `Users` row is created for that subject with the Keycloak username, email, and name

#### Scenario: Existing user is updated from Keycloak

- **WHEN** the sync enumerates a Keycloak user that already has a local `Users` row
- **THEN** that row's username, email, name, and active state are updated to match Keycloak

#### Scenario: Disabled Keycloak user is mirrored as inactive

- **WHEN** the sync enumerates a Keycloak user that is disabled
- **THEN** the local `Users` row is marked inactive
- **AND** authorization fail-closes for that user (they resolve to no permissions)

#### Scenario: A mirrored user has no access until assigned

- **WHEN** a user is newly mirrored into `Users`
- **THEN** they hold no `UserRole` and resolve to an empty permission set until an admin assigns them a role

#### Scenario: Identity provider not linked

- **WHEN** the Keycloak admin connection is not configured
- **THEN** the job does nothing (no directory call, no writes) and leaves existing data untouched

#### Scenario: Sync failure is recorded, not partial

- **WHEN** the directory call fails (e.g. the admin API is unavailable)
- **THEN** a sync issue is recorded and no partial user writes are committed
