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

One action on this log is raised by a different aggregate: `PrimaryContactChanged`. The primary marker lives on
the contact, so the contact raises the event, and its handler writes the partner's row as well as the contact's.
The log a reader consults for "who is this partner's main contact, and when did that change" is the partner's,
and moving where the marker is stored SHALL NOT move where the decision is recorded.

That action counts decisions, not writes. Moving the marker from one contact to another takes two aggregates and
therefore two marker events — a clear and a set — and SHALL append exactly one `PrimaryContactChanged` row,
naming the incoming contact. The clear that is half of such a handover SHALL identify the contact taking the
marker over, and its handler SHALL leave the partner's row to the set that follows. A clear that stands alone —
the request naming no contact, or a contact leaving its partner — SHALL append its own row. Both events of a
handover carry the same `OccurredOnUtc`, so two rows would not merely duplicate the entry: no ordering of the log
could then recover which of "cleared" and "set" is current.

The contact's own log counts differently, and SHALL keep a row for **each** marker move: losing the marker is a
fact about the contact that happened, whatever the partner's log chooses to record.

The record's `OccurredOnUtc` SHALL be the event's `OccurredOnUtc`. A rejected transition, or a no-op change, raises
no event, so it appends no record.

#### Scenario: A lifecycle transition appends a log row

- **WHEN** a partner is suspended and the command commits
- **THEN** exactly one activity-log row exists for that partner with action `Suspended` and the transition's
  timestamp

#### Scenario: A compliance transition appends a log row

- **WHEN** a partner's due-diligence status changes and the command commits
- **THEN** exactly one activity-log row exists for that partner with action `DueDiligenceChanged`

#### Scenario: Creation appends a log row

- **WHEN** a partner is created and the command commits
- **THEN** an activity-log row exists for that partner with action `Created`

#### Scenario: A rejected transition appends nothing

- **WHEN** a status change is rejected as a business-rule violation
- **THEN** no activity-log row is written, no event having been raised

#### Scenario: Choosing the primary contact appends a log row

- **WHEN** a partner's primary contact is changed and the command commits
- **THEN** exactly one activity-log row exists for that partner with action `PrimaryContactChanged`

#### Scenario: The primary-contact row survives the marker moving

- **WHEN** the primary contact changes, an event raised by the contact rather than by the partner
- **THEN** the partner's log still gains its `PrimaryContactChanged` row, and the contact's log gains its own

#### Scenario: Switching the primary from one contact to another appends one row

- **WHEN** a partner whose primary contact is A has it set to B, and the command commits
- **THEN** exactly one activity-log row exists for that partner with action `PrimaryContactChanged`, naming B
- **AND** both contacts' own logs gain a row — A's `PrimaryMarkerCleared`, B's `MarkedPrimary`

#### Scenario: Clearing the primary contact still appends its own row

- **WHEN** a partner's primary contact is cleared, no contact taking the marker over
- **THEN** exactly one activity-log row exists for that partner with action `PrimaryContactChanged` reading as
  cleared
