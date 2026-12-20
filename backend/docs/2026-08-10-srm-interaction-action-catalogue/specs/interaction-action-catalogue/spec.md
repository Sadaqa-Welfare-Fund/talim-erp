## ADDED Requirements

### Requirement: The system exposes the action codes its activity logs hold

The system SHALL expose a read returning the distinct action codes recorded across every SRM activity log, so a
client filtering the interaction feed by action can offer the values that exist rather than ask a user to type
one.

The codes SHALL be read from the recorded rows, not from a list declared beside them. An action a module begins
recording SHALL appear in this read without any change to the read itself.

#### Scenario: The codes come back deduplicated

- **WHEN** several logs record the same action code
- **THEN** it appears once

#### Scenario: A newly recorded action appears with no code change

- **WHEN** a module records an action code that has never been recorded before
- **THEN** the next request returns it

#### Scenario: An action no log holds is absent

- **WHEN** no row anywhere carries a given code
- **THEN** that code is not returned

#### Scenario: Nothing recorded returns an empty list

- **WHEN** no activity has been recorded at all
- **THEN** an empty list is returned rather than an error

### Requirement: Each action names the entity types that record it

Every returned code SHALL carry the entity types whose logs hold it, named with the same vocabulary the feed's
`entityTypes` filter uses.

This is what lets a client narrow the offered values to the types the reader is already filtering by. Offering an
action that only tasks record to somebody filtering partners would advertise a filter guaranteed to return
nothing, which is worse than omitting it.

#### Scenario: An action recorded by one type names that type

- **WHEN** only the task log records `Blocked`
- **THEN** `Blocked` comes back naming tasks and nothing else

#### Scenario: An action recorded by several types names all of them

- **WHEN** both the partner and project logs record `Approved`
- **THEN** `Approved` comes back naming both

#### Scenario: The type names match the feed's filter vocabulary

- **WHEN** any action is returned
- **THEN** the type names it carries are values the feed's `entityTypes` filter accepts

### Requirement: The catalogue describes the vocabulary, not the current feed

The read SHALL accept no filters. It answers "what actions exist", not "what actions are in the page I am
looking at": a value recorded once and never since is still a legal filter, and narrowing the catalogue by a
window or an actor would make a control's contents depend on filters the reader has not chosen yet.

The codes SHALL be returned in a stable order, so a control built from them does not reshuffle between requests.

#### Scenario: A filter sent to the catalogue changes nothing

- **WHEN** the read is requested with query parameters the feed would accept
- **THEN** the same complete vocabulary is returned

#### Scenario: An action outside the feed's default window is still offered

- **WHEN** a code was last recorded long ago
- **THEN** it is still returned

#### Scenario: The order is stable

- **WHEN** the read is requested twice with the same data
- **THEN** the codes come back in the same order

### Requirement: The catalogue is gated by the interaction feed's permission

The read SHALL require `srm:interactions.read` — the same auditing right the feed requires, for the same reason:
knowing which acts the system records is knowing what it records.

#### Scenario: Without the permission the catalogue is refused

- **WHEN** a caller without `srm:interactions.read` requests the catalogue
- **THEN** the system denies the request

#### Scenario: Resource permissions do not imply the catalogue

- **WHEN** a caller holds every per-resource read permission but not `srm:interactions.read`
- **THEN** the catalogue is still denied
