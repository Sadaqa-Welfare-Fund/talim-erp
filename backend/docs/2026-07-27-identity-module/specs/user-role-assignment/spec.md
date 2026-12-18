# user-role-assignment Specification

## Purpose
Assigning and revoking a user's roles as `UserRole` records keyed on the canonical local user UUID, the endpoints
that administer them, and the fail-closed rule that an inactive user resolves to no permissions whatever they hold.

## Requirements

### Requirement: Assignment aggregate keyed on local user UUID

The system SHALL model a user's roles as `UserRole` assignment records, each pairing a canonical local user UUID
(ADR-0005) with a local `Role` id. The pair `(UserId, RoleId)` SHALL be unique. The `UserId` SHALL reference the
local user identity, never the external IdP subject.

#### Scenario: Assignment stores the local identifiers

- **WHEN** a `UserRole` is created for a user UUID and a role id
- **THEN** the record persists that exact `(UserId, RoleId)` pair
- **AND** the `UserId` is the local user UUID, not the external subject claim

#### Scenario: Duplicate pair is rejected by the store

- **WHEN** a second `UserRole` with the same `(UserId, RoleId)` is persisted
- **THEN** the unique constraint SHALL prevent a duplicate row

### Requirement: Assign a role to a user

The system SHALL expose `POST /api/identity/users/{id}/roles` that assigns a role to the user identified by `{id}`.
The endpoint SHALL be gated by an `srm`-style permission. Assignment SHALL be idempotent: re-assigning a role the
user already holds SHALL succeed without creating a duplicate.

#### Scenario: New role assigned

- **WHEN** an authorized caller assigns a role the user does not yet hold
- **THEN** a `UserRole` record is created for that `(UserId, RoleId)` pair
- **AND** the endpoint returns success

#### Scenario: Re-assigning an existing role is idempotent

- **WHEN** an authorized caller assigns a role the user already holds
- **THEN** no duplicate record is created
- **AND** the endpoint returns success

#### Scenario: Assignment has no effect on access in this change

- **WHEN** a role is assigned to a user
- **THEN** the user's effective permissions are unchanged until the resolver reads `UserRole` (a later change)

#### Scenario: Caller lacks permission

- **WHEN** a caller without the required `srm` permission calls the endpoint
- **THEN** the request is rejected as forbidden

### Requirement: Revoke a role from a user

The system SHALL expose `DELETE /api/identity/users/{id}/roles/{roleId}` that removes the role from the user. Revoke
SHALL be gated by the same `srm`-style permission and SHALL be a no-op when the user does not hold the role.

#### Scenario: Held role revoked

- **WHEN** an authorized caller revokes a role the user holds
- **THEN** the corresponding `UserRole` record is removed
- **AND** the endpoint returns success

#### Scenario: Revoking an unheld role is a no-op

- **WHEN** an authorized caller revokes a role the user does not hold
- **THEN** no record is changed
- **AND** the endpoint returns success

### Requirement: List a user's assigned roles

The system SHALL expose a read of the roles currently assigned to a user, so administration surfaces can show and
confirm assignment state.

#### Scenario: Read reflects current assignments

- **WHEN** an authorized caller reads a user's roles
- **THEN** the response lists exactly the roles the user currently holds

### Requirement: Inactive user resolves to no permissions

The system SHALL fail-closed when the authenticated subject resolves to a local `User` that is inactive: an
inactive user (`IsActive == false`) SHALL resolve to an empty permission set regardless of their `UserRole`
assignments. Only an active, assigned user resolves to a non-empty set.

#### Scenario: Active user with a role keeps their permissions

- **WHEN** an active user holds a `UserRole` mapped to permissions
- **THEN** the effective permission set includes those permissions

#### Scenario: Inactive user gets no permissions

- **WHEN** the resolved local user is inactive
- **THEN** the effective permission set is empty even if the user holds role assignments
- **AND** no error is raised
