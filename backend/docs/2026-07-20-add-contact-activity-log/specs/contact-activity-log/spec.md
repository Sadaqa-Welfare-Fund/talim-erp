## ADDED Requirements

### Requirement: A contact activity log is an append-only record

The system SHALL keep, per contact, an append-only `ContactActivityLog` — one row per logged Contact domain event,
carrying the contact id, an action, a description, and the moment the event occurred (`OccurredOnUtc`). Rows SHALL
never be mutated or deleted. The actor and write time come from the central audit columns (`CreatedBy`,
`CreatedOnUtc`); the description SHALL be bounded by a slice-local maximum, truncated by the factory. This mirrors
the Partner, Campaign and Project activity logs; Contact keeps its `IsActive` two-axis shape — it gains a log, not
a status machine.

#### Scenario: An entry is append-only

- **WHEN** a logged contact event occurs
- **THEN** a new `ContactActivityLog` row is added and no existing row is changed

### Requirement: A contact's audit-worthy acts raise domain events that are logged

Contact SHALL raise a same-module domain event for each audit-worthy act, and a same-module handler SHALL append
exactly one `ContactActivityLog` row per event, committing atomically with the change. The logged actions are:

- creation → `Created`
- `Activate` → `Activated`
- `Deactivate` → `Deactivated`
- `LinkToPartner` with a partner id → `LinkedToPartner` (the partner id in the description)
- `LinkToPartner` with null → `UnlinkedFromPartner`

Each of `Activate`, `Deactivate` and `LinkToPartner` SHALL be idempotent — a flip to the state already held is a
no-op that raises no event and appends no row. Profile edits (rename, channels, languages, additional
emails/phones, job title, location) SHALL NOT be logged — they are covered by the `LastModifiedBy` audit columns.
The domain SHALL read no clock — `nowUtc` is supplied by the caller.

#### Scenario: Deactivating appends a Deactivated row

- **WHEN** an active contact is deactivated and the command commits
- **THEN** exactly one activity-log row exists with action `Deactivated` and the event's timestamp

#### Scenario: Linking to a partner is logged with the partner id

- **WHEN** a contact is linked to a partner and the command commits
- **THEN** an activity-log row exists with action `LinkedToPartner` carrying the partner id in its description

#### Scenario: Being adopted as a partner's primary is logged on the contact

- **WHEN** an unlinked contact is adopted as a partner's primary contact
- **THEN** the contact's log gains a `LinkedToPartner` row (the partner separately logs `PrimaryContactChanged`)

#### Scenario: A no-op act raises nothing

- **WHEN** an already-active contact is activated (or an already-linked contact is linked to the same partner)
- **THEN** no event is raised and no activity-log row is appended

#### Scenario: A profile edit is not logged

- **WHEN** a contact's name, channels or languages are changed
- **THEN** no activity-log row is appended for the edit

### Requirement: A contact's activity log is readable, paged and newest-first

The system SHALL expose `GET /api/contacts/{id}/activity` returning a contact's activity log as a page ordered by
`OccurredOnUtc` descending, gated by `srm:contacts.read`. The page SHALL be defined by a page number and size and
SHALL carry a total count reflecting the whole log for that contact, not the page. Each item SHALL carry its
action, description, the occurrence time, and the actor.

#### Scenario: The log reads newest-first

- **WHEN** a contact's activity log is read
- **THEN** the rows are returned ordered by occurrence time, newest first, with a total count over the whole log

#### Scenario: Reading requires the read permission

- **WHEN** a user without `srm:contacts.read` reads a contact's activity log
- **THEN** the system denies the request
