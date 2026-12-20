## MODIFIED Requirements

### Requirement: Every partner domain event appends exactly one log record

Each Partner domain event SHALL, through its same-module handler, append exactly one `PartnerActivityLog` record
describing the move. The record SHALL be written through the bespoke repository and SHALL commit atomically with
the state change that raised the event (staged on the module `DbContext`, flushed by the transaction behavior).
The logged actions SHALL cover the whole event surface:

- `PartnerCreatedDomainEvent` → action `Created`
- `PartnerActivatedDomainEvent` → `Activated`
- `PartnerSuspendedDomainEvent` → `Suspended`
- `PartnerArchivedDomainEvent` → `Archived`
- `PartnerRestoredDomainEvent` → `Restored`
- `PartnerMouSignedDomainEvent` → `MouSigned`
- `PartnerApprovedForNewProjectsDomainEvent` → `Approved`
- `PartnerApprovalRevokedDomainEvent` → `ApprovalRevoked`
- `PartnerDueDiligenceChangedDomainEvent` → `DueDiligenceChanged`
- `PartnerPrimaryContactChangedDomainEvent` → `PrimaryContactChanged`

The record's `OccurredOnUtc` SHALL be the event's `OccurredOnUtc`. A rejected transition, or a no-op change, raises
no event, so it appends no record.

#### Scenario: A lifecycle transition appends a log row

- **WHEN** a partner is suspended and the command commits
- **THEN** exactly one activity-log row exists for that partner with action `Suspended` and the transition's
  timestamp

#### Scenario: Choosing the primary contact appends a log row

- **WHEN** a partner's primary contact is changed and the command commits
- **THEN** exactly one activity-log row exists for that partner with action `PrimaryContactChanged`
