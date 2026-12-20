## ADDED Requirements

### Requirement: A partner activity log is an append-only record

The system SHALL persist a `PartnerActivityLog` aggregate — one row per logged event — carrying the partner id,
an action code, a human-readable description, and the moment the logged event occurred (`OccurredOnUtc`). The
actor and the write time SHALL come from the central audit columns (`CreatedBy`, `CreatedOnUtc`), not from
hand-written fields. The description SHALL be truncated to a bounded maximum by the factory, so no caller has to
guard length and no log type can silently exceed it. Records SHALL be created only through the factory and SHALL
NOT be edited or deleted through the domain.

#### Scenario: A log row carries the event's data

- **WHEN** a partner activity log is created from an event with a partner id, an action, a description and a
  timestamp
- **THEN** the row carries those values, with `OccurredOnUtc` set to the supplied timestamp — not one the domain
  read from a clock

#### Scenario: An over-long description is truncated

- **WHEN** a partner activity log is created with a description longer than the bounded maximum
- **THEN** the stored description is truncated to that maximum rather than rejected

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

The record's `OccurredOnUtc` SHALL be the event's `OccurredOnUtc`. A rejected transition raises no event, so it
appends no record.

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

### Requirement: A partner's activity log is readable, paged and newest-first

The system SHALL expose a read endpoint returning a partner's activity log as a page ordered by `OccurredOnUtc`
descending, gated by the partner read permission. The page SHALL be defined by a page number and size and SHALL
carry a total count reflecting the whole log for that partner, not the page. Each item SHALL carry its action,
description, the occurrence time, and the actor.

#### Scenario: The log reads newest-first

- **WHEN** a partner with several logged events has its activity requested
- **THEN** the response lists the records for that partner ordered from most to least recent

#### Scenario: The log is scoped to the partner

- **WHEN** the activity of one partner is requested
- **THEN** the response contains only that partner's records, none from another partner

#### Scenario: Reading requires the partner read permission

- **WHEN** a user without `srm:partners.read` requests a partner's activity
- **THEN** the system denies the request

#### Scenario: Count reflects the whole log, not the page

- **WHEN** a partner's activity is requested with a page size smaller than the number of records
- **THEN** the total count is the number of records for that partner
