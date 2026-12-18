# user-provisioning Specification

## Purpose
Admin-driven creation of a user in the external identity provider and the local mirror, the configuration-gated
temporary-password variant used while federated sign-in is unavailable, and the two-step access model: creating a
user grants no role.

## Requirements

### Requirement: An admin can provision a user in the identity provider and the local mirror

The system SHALL expose an `authz.manage`-gated endpoint that accepts an email address and a display name, creates
the corresponding user in the external identity provider as enabled and without a credential, and persists a local
mirror row keyed by the identifier the provider returns. The display name SHALL be split on the first space into
first and last name. The email SHALL be used as the provider username. The response SHALL be `201 Created` with a
`Location` header addressing the created user, and a body carrying both the local id and the external id.

#### Scenario: User is created in the provider and mirrored locally

- **WHEN** an authorized admin submits an email and display name
- **THEN** the user is created in the identity provider as enabled, with the email as username, the display name
  split into first and last name, and no credential
- **AND** a local mirror row is persisted keyed by the external identifier returned by the provider
- **AND** the response is `201 Created` with a `Location` header and a body containing the local id and external id

#### Scenario: The user already exists locally

- **WHEN** the identifier returned by the provider already has a local mirror row
- **THEN** the existing row is returned and no duplicate is created

#### Scenario: The email is already registered in the provider

- **WHEN** the identity provider rejects the creation because the email is already registered
- **THEN** the request is rejected as a conflict
- **AND** the provider's error detail is recorded in the log and not returned to the caller

#### Scenario: Caller lacks permission

- **WHEN** a caller without `authz.manage` submits a creation request
- **THEN** the request is rejected as forbidden

#### Scenario: Invalid input

- **WHEN** the submitted email is not a valid address, or the display name is missing
- **THEN** the request is rejected as invalid and nothing is created in the identity provider

### Requirement: A provisioned user holds no access until a role is granted

Creating a user SHALL NOT grant any role or permission. Access SHALL be granted as a separate, explicit step through
the existing role-assignment endpoint. The creation response SHALL report the user as holding no roles.

#### Scenario: A newly created user has no roles

- **WHEN** a user has just been created
- **THEN** the response reports an empty role collection
- **AND** the user holds no permission until a role is assigned

#### Scenario: Access is granted as a second step

- **WHEN** an admin assigns a role to the created user through the role-assignment endpoint
- **THEN** the user holds that role and its permissions

### Requirement: A configuration-gated variant provisions a temporary password

The system SHALL expose a second `authz.manage`-gated endpoint that additionally accepts a temporary password and
provisions the identity-provider account with it, so that an account able to sign in without federated identity can
be created for testing. This endpoint SHALL be disabled by default and SHALL respond as if it does not exist while
disabled. Apart from the credential, its behaviour SHALL be identical to the standard creation endpoint.

#### Scenario: Disabled by default

- **WHEN** the temporary-password provisioning setting is not enabled and an authorized admin calls the endpoint
- **THEN** the response is `404 Not Found` and nothing is created

#### Scenario: Enabled, a signing-in account is provisioned

- **WHEN** the setting is enabled and an authorized admin submits an email, display name and temporary password
- **THEN** the user is created in the identity provider with that password marked as temporary
- **AND** the user is mirrored locally exactly as the standard endpoint would mirror it
- **AND** the response is `201 Created`

#### Scenario: Still gated by permission

- **WHEN** the setting is enabled but the caller lacks `authz.manage`
- **THEN** the request is rejected as forbidden

#### Scenario: Missing temporary password

- **WHEN** the setting is enabled and the request omits the temporary password
- **THEN** the request is rejected as invalid

### Requirement: Identity-provider admin failures are distinguishable

Failures returned by the identity provider's admin API SHALL be surfaced with their status distinguished, so that a
conflict is reported as a conflict rather than an unclassified server error. The provider's response body SHALL be
recorded in the log to make the cause diagnosable, and SHALL NOT be included in the response to the caller.

#### Scenario: Conflict is reported as a conflict

- **WHEN** the provider rejects an admin call with a conflict status
- **THEN** the caller receives a conflict response, not a generic server error

#### Scenario: Other provider failures are diagnosable

- **WHEN** the provider rejects an admin call with any other failure status
- **THEN** the status and response body are recorded in the log
- **AND** the caller receives an error response without the provider's message
