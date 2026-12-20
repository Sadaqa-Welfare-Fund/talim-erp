## ADDED Requirements

### Requirement: Partner approval gate

The system SHALL approve or revoke a partner for new projects only through `PUT /api/partners/{id}/approval`,
gated by `srm:partners.manage`. The body carries `approved` (bool) and an optional `reason`. On approve,
the aggregate SHALL record `approvedForNewProjects = true` together with `approvedOnUtc`, `approvedByUserId`
(the current user, null when unresolved) and `approvalReason`; on revoke it SHALL clear the gate and record
the revoke actor, timestamp and reason. Each transition SHALL raise a domain event. The approval gate SHALL
NOT be settable through create or update.

#### Scenario: Approve records an audit trail

- **WHEN** a caller with `srm:partners.manage` sends `PUT /api/partners/{id}/approval` with `{ "approved": true, "reason": "Board approved" }`
- **THEN** the partner is approved for new projects with `approvedOnUtc` set, `approvalReason` "Board approved", and the response reflects the approved gate

#### Scenario: Revoke clears the gate

- **WHEN** a caller with `srm:partners.manage` sends `{ "approved": false, "reason": "MoU lapsed" }` for an approved partner
- **THEN** the partner is no longer approved for new projects and the revoke is recorded

#### Scenario: No permission

- **WHEN** a caller without `srm:partners.manage` calls the approval endpoint
- **THEN** the system responds `403` and the gate is unchanged

#### Scenario: Actor is null when no user is resolved

- **WHEN** approval happens with no resolved current user (User mirror not yet available)
- **THEN** the approval still succeeds and `approvedByUserId` is null

#### Scenario: A missing partner returns not found

- **WHEN** the approval endpoint is called for an id that does not exist
- **THEN** the system responds `404`

### Requirement: Partner MoU signature

The system SHALL record a partner's MoU signature through `POST /api/partners/{id}/mou`, gated by
`srm:partners.manage`. Signing SHALL set `mouSigned = true` together with `mouSignedOnUtc` and
`mouSignedByUserId` (current user, null when unresolved), and raise a domain event. MoU signing is a
one-way record — there is no un-sign.

#### Scenario: Signing records timestamp and actor

- **WHEN** a caller with `srm:partners.manage` sends `POST /api/partners/{id}/mou`
- **THEN** the partner has `mouSigned = true` with `mouSignedOnUtc` set, and the response reflects it

#### Scenario: A missing partner returns not found

- **WHEN** the MoU endpoint is called for an id that does not exist
- **THEN** the system responds `404`

### Requirement: Partner due-diligence transition

The system SHALL change a partner's due-diligence status only through `PUT /api/partners/{id}/due-diligence`,
gated by `srm:partners.manage`, taking the target `DueDiligenceStatus` name. An unknown status name SHALL be
rejected with a validation problem. The transition SHALL raise a domain event. Due-diligence SHALL NOT be
settable through create or update.

#### Scenario: Setting a known status succeeds

- **WHEN** a caller with `srm:partners.manage` sends `{ "status": "Approved" }` to the due-diligence endpoint
- **THEN** the partner's due-diligence status becomes `Approved` and the response reflects it

#### Scenario: An unknown status is rejected

- **WHEN** the target status is not a valid `DueDiligenceStatus` name
- **THEN** the request is rejected with a validation problem and the status is unchanged

#### Scenario: A missing partner returns not found

- **WHEN** the due-diligence endpoint is called for an id that does not exist
- **THEN** the system responds `404`

### Requirement: Partner reads expose governance audit fields

Partner read responses (get-by-id) SHALL expose the governance audit fields: `approvedOnUtc`, `approvedBy`,
`approvalReason`, `mouSignedOnUtc` and `mouSignedBy`, each null when the corresponding action has not
occurred.

#### Scenario: Approved partner carries approval audit

- **WHEN** an approved partner is read
- **THEN** the response includes `approvedOnUtc`, `approvalReason`, and `approvedBy` (null until a user is resolvable)

#### Scenario: Unapproved partner carries null audit fields

- **WHEN** a partner that was never approved or MoU-signed is read
- **THEN** `approvedOnUtc`, `approvalReason`, `approvedBy`, `mouSignedOnUtc` and `mouSignedBy` are all null
