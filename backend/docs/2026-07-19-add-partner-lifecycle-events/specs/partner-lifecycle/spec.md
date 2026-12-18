## ADDED Requirements

### Requirement: A partner moves through a guarded status machine

A partner's status SHALL change only through named transitions on the aggregate, each enforcing the legal moves;
an illegal move SHALL be a business-rule violation (mapped to a 400 by the pipeline). Status SHALL NOT be settable
through create or the full-replace edit.

- `Activate`: Draft or Suspended → Active
- `Suspend`: Active → Suspended
- `Archive`: any status except Archived → Archived
- `Restore`: Archived → Active

A partner is born Draft. The status endpoint names the target state and routes it to the matching transition
(target Active is `Restore` from Archived, `Activate` otherwise); Draft is not a reachable target.

#### Scenario: Suspended partner reactivated

- **WHEN** `Activate` is called on a Suspended partner
- **THEN** the partner's status becomes Active

#### Scenario: Archiving is allowed from any live status

- **WHEN** `Archive` is called on a Draft, Active or Suspended partner
- **THEN** the partner's status becomes Archived

#### Scenario: Archived partner restored to Active

- **WHEN** `Restore` is called on an Archived partner
- **THEN** the partner's status becomes Active

#### Scenario: Illegal transition rejected

- **WHEN** `Suspend` is called on a partner that is not Active
- **THEN** the system rejects the request with a business-rule violation and the status is unchanged

### Requirement: Each lifecycle transition raises a domain event

Every guarded lifecycle transition SHALL raise a same-module domain event announcing the move, mirroring the
partner's compliance transitions (MoU, approval, due-diligence) and sadaqa's `Asset`. A silent lifecycle is the
one part of a rich aggregate with no observability, which this closes.

- `Activate` → `PartnerActivatedDomainEvent`
- `Suspend` → `PartnerSuspendedDomainEvent`
- `Archive` → `PartnerArchivedDomainEvent`
- `Restore` → `PartnerRestoredDomainEvent`

Each event SHALL carry the partner id and the transition timestamp. The domain SHALL read no clock: the timestamp
SHALL be an explicit `nowUtc` parameter on the transition method, supplied by the handler from `TimeProvider`.
Each event SHALL have a same-module `INotificationHandler` — an event without a handler is not a valid unit (the
Mediator generator fails the build without one).

#### Scenario: Activate raises its event with the supplied timestamp

- **WHEN** `Activate` is called with a timestamp on a Suspended partner
- **THEN** the partner registers a `PartnerActivatedDomainEvent` carrying the partner id and that timestamp

#### Scenario: Suspend raises its event

- **WHEN** `Suspend` is called on an Active partner
- **THEN** the partner registers a `PartnerSuspendedDomainEvent` carrying the partner id and the supplied timestamp

#### Scenario: Archive raises its event

- **WHEN** `Archive` is called on a live partner
- **THEN** the partner registers a `PartnerArchivedDomainEvent` carrying the partner id and the supplied timestamp

#### Scenario: Restore raises its event

- **WHEN** `Restore` is called on an Archived partner
- **THEN** the partner registers a `PartnerRestoredDomainEvent` carrying the partner id and the supplied timestamp

#### Scenario: An illegal transition raises no event

- **WHEN** a transition is rejected as a business-rule violation
- **THEN** no lifecycle domain event is registered, the status being unchanged

#### Scenario: Every lifecycle event has a handler

- **WHEN** the module is built
- **THEN** each lifecycle event has a same-module `INotificationHandler`, so the build succeeds and the event is dispatched on commit
