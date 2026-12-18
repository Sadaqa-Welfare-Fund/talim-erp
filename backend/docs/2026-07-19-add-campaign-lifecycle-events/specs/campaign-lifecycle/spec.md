## ADDED Requirements

### Requirement: A campaign moves through a guarded status machine

A campaign's status SHALL change only through named transitions on the aggregate, each enforcing the legal moves;
an illegal move SHALL be a business-rule violation (mapped to a 400 by the pipeline). Status SHALL NOT be settable
through create or the full-replace edit.

- `Plan`: Draft → Planned
- `Activate`: Draft or Planned → Active
- `Complete`: Active → Completed
- `Reopen`: Completed → Active
- `Archive`: any status except Archived → Archived
- `Restore`: Archived → Active

A campaign is born Draft. The status endpoint names the target state and routes it to the matching transition
(target Active is `Restore` from Archived, `Reopen` from Completed, `Activate` otherwise); Draft is not a
reachable target.

#### Scenario: Draft campaign is planned

- **WHEN** `Plan` is called on a Draft campaign
- **THEN** the campaign's status becomes Planned

#### Scenario: Completed campaign reopened

- **WHEN** `Reopen` is called on a Completed campaign
- **THEN** the campaign's status becomes Active

#### Scenario: Archiving is allowed from any live status

- **WHEN** `Archive` is called on a campaign that is not already Archived
- **THEN** the campaign's status becomes Archived

#### Scenario: Illegal transition rejected

- **WHEN** `Complete` is called on a campaign that is not Active
- **THEN** the system rejects the request with a business-rule violation and the status is unchanged

### Requirement: Each lifecycle transition raises a domain event

Every guarded lifecycle transition SHALL raise a same-module domain event announcing the move, mirroring
`CampaignCreatedDomainEvent`, the Partner lifecycle events, and sadaqa's `Asset`. A silent lifecycle is the one
part of a rich aggregate with no observability, which this closes.

- `Plan` → `CampaignPlannedDomainEvent`
- `Activate` → `CampaignActivatedDomainEvent`
- `Complete` → `CampaignCompletedDomainEvent`
- `Reopen` → `CampaignReopenedDomainEvent`
- `Archive` → `CampaignArchivedDomainEvent`
- `Restore` → `CampaignRestoredDomainEvent`

Each event SHALL carry the campaign id and the transition timestamp. The domain SHALL read no clock: the timestamp
SHALL be an explicit `nowUtc` parameter on the transition method, supplied by the handler from `TimeProvider`.
Each event SHALL have a same-module `INotificationHandler` — an event without a handler is not a valid unit (the
Mediator generator fails the build without one).

#### Scenario: Plan raises its event with the supplied timestamp

- **WHEN** `Plan` is called with a timestamp on a Draft campaign
- **THEN** the campaign registers a `CampaignPlannedDomainEvent` carrying the campaign id and that timestamp

#### Scenario: Activate raises its event

- **WHEN** `Activate` is called on a Draft or Planned campaign
- **THEN** the campaign registers a `CampaignActivatedDomainEvent` carrying the campaign id and the supplied timestamp

#### Scenario: Complete raises its event

- **WHEN** `Complete` is called on an Active campaign
- **THEN** the campaign registers a `CampaignCompletedDomainEvent` carrying the campaign id and the supplied timestamp

#### Scenario: Reopen raises its event

- **WHEN** `Reopen` is called on a Completed campaign
- **THEN** the campaign registers a `CampaignReopenedDomainEvent` carrying the campaign id and the supplied timestamp

#### Scenario: Archive raises its event

- **WHEN** `Archive` is called on a live campaign
- **THEN** the campaign registers a `CampaignArchivedDomainEvent` carrying the campaign id and the supplied timestamp

#### Scenario: Restore raises its event

- **WHEN** `Restore` is called on an Archived campaign
- **THEN** the campaign registers a `CampaignRestoredDomainEvent` carrying the campaign id and the supplied timestamp

#### Scenario: An illegal transition raises no event

- **WHEN** a transition is rejected as a business-rule violation
- **THEN** no lifecycle domain event is registered, the status being unchanged

#### Scenario: Every lifecycle event has a handler

- **WHEN** the module is built
- **THEN** each lifecycle event has a same-module `INotificationHandler`, so the build succeeds and the event is dispatched on commit
