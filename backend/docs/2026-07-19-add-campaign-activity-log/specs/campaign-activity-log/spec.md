## ADDED Requirements

### Requirement: A campaign activity log is an append-only record

The system SHALL persist a `CampaignActivityLog` aggregate — one row per logged event — carrying the campaign id,
an action code, a human-readable description, and the moment the logged event occurred (`OccurredOnUtc`). The
actor and the write time SHALL come from the central audit columns (`CreatedBy`, `CreatedOnUtc`), not from
hand-written fields. The description SHALL be truncated to a bounded maximum by the factory — a slice-local
maximum that guards this log's own column — so no caller has to guard length. Records SHALL be created only
through the factory and SHALL NOT be edited or deleted through the domain.

#### Scenario: A log row carries the event's data

- **WHEN** a campaign activity log is created from an event with a campaign id, an action, a description and a
  timestamp
- **THEN** the row carries those values, with `OccurredOnUtc` set to the supplied timestamp — not one the domain
  read from a clock

#### Scenario: An over-long description is truncated

- **WHEN** a campaign activity log is created with a description longer than the bounded maximum
- **THEN** the stored description is truncated to that maximum rather than rejected

### Requirement: Every campaign domain event appends exactly one log record

Each Campaign domain event SHALL, through its same-module handler, append exactly one `CampaignActivityLog`
record describing the move. The record SHALL be written through the bespoke repository and SHALL commit
atomically with the state change that raised the event (staged on the module `DbContext`, flushed by the
transaction behavior). The logged actions SHALL cover the whole event surface:

- `CampaignCreatedDomainEvent` → action `Created`
- `CampaignPlannedDomainEvent` → `Planned`
- `CampaignActivatedDomainEvent` → `Activated`
- `CampaignCompletedDomainEvent` → `Completed`
- `CampaignReopenedDomainEvent` → `Reopened`
- `CampaignArchivedDomainEvent` → `Archived`
- `CampaignRestoredDomainEvent` → `Restored`

The record's `OccurredOnUtc` SHALL be the event's `OccurredOnUtc`. A rejected transition raises no event, so it
appends no record.

#### Scenario: A lifecycle transition appends a log row

- **WHEN** a campaign is completed and the command commits
- **THEN** exactly one activity-log row exists for that campaign with action `Completed` and the transition's
  timestamp

#### Scenario: Creation appends a log row

- **WHEN** a campaign is created and the command commits
- **THEN** an activity-log row exists for that campaign with action `Created`

#### Scenario: A rejected transition appends nothing

- **WHEN** a status change is rejected as a business-rule violation
- **THEN** no activity-log row is written, no event having been raised

### Requirement: A campaign's activity log is readable, paged and newest-first

The system SHALL expose a read endpoint returning a campaign's activity log as a page ordered by `OccurredOnUtc`
descending, gated by the campaign read permission. The page SHALL be defined by a page number and size and SHALL
carry a total count reflecting the whole log for that campaign, not the page. Each item SHALL carry its action,
description, the occurrence time, and the actor.

#### Scenario: The log reads newest-first

- **WHEN** a campaign with several logged events has its activity requested
- **THEN** the response lists the records for that campaign ordered from most to least recent

#### Scenario: The log is scoped to the campaign

- **WHEN** the activity of one campaign is requested
- **THEN** the response contains only that campaign's records, none from another campaign

#### Scenario: Reading requires the campaign read permission

- **WHEN** a user without `srm:campaigns.read` requests a campaign's activity
- **THEN** the system denies the request

#### Scenario: Count reflects the whole log, not the page

- **WHEN** a campaign's activity is requested with a page size smaller than the number of records
- **THEN** the total count is the number of records for that campaign
