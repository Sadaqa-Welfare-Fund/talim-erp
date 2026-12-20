## ADDED Requirements

### Requirement: The system exposes a reverse-chronological feed of recorded activity

The system SHALL expose a read returning recorded SRM activity from every activity log as one page ordered by
occurrence time, newest first, with ties broken deterministically. The feed SHALL compose the logs rather than
duplicate them: an action a log records is an action the feed shows, with no second write and no second source of
truth.

#### Scenario: Activity from several logs appears in one feed

- **WHEN** a partner is edited, a task is completed and a campaign is activated
- **THEN** one request returns all three, ordered newest first

#### Scenario: A new action needs no work to appear

- **WHEN** a log begins recording an action the feed has never seen
- **THEN** it appears in the feed with no change to the feed itself

#### Scenario: The order is stable across requests

- **WHEN** several rows share an occurrence time because they were written in one transaction
- **THEN** repeating the request returns them in the same order, and no row appears on two pages while another
  appears on none

### Requirement: A feed item says what happened, to what, by whom and when

Each item SHALL carry the entity type, the entity id, the entity's name, the action code, the description the log
recorded, the occurrence time, and the acting user. The description SHALL be the one the log stored, unaltered:
the feed presents recorded history and does not compose new prose over it.

#### Scenario: An item identifies its subject

- **WHEN** an item describes a partner being edited
- **THEN** it carries the entity type for partners, that partner's id and that partner's name

#### Scenario: The description is the recorded one

- **WHEN** a log stored a description
- **THEN** the feed returns that text unchanged

#### Scenario: The actor is the audit stamp, resolved to a name

- **WHEN** an item's row was written by a known user
- **THEN** the item carries that user's id and display name

#### Scenario: A row written with no user context still appears

- **WHEN** an item's row carries no audit stamp
- **THEN** the item is returned with no actor rather than omitted

### Requirement: Entity names are resolved when the feed is read, in batches

The entity name SHALL be resolved at read time from the entity's current record — not stored on the log row and
not resolved per item. The feed SHALL issue at most one lookup per entity type present on the page, and SHALL
issue none for a type the page did not return.

Because the name is resolved rather than snapshotted, an item SHALL show the entity's **current** name. This is
deliberate: a reader of this feed is looking for the record, and a renamed partner is the same partner.

#### Scenario: One lookup per type, not per item

- **WHEN** a page contains twelve items about partners and four about tasks
- **THEN** the partners are named in one lookup and the tasks in one lookup

#### Scenario: A type absent from the page is not looked up

- **WHEN** a page contains no campaign items
- **THEN** no campaign lookup is issued

#### Scenario: A renamed entity reads under its new name

- **WHEN** a partner is renamed after activity about it was recorded
- **THEN** the existing items about it show the new name

#### Scenario: An unresolvable name does not drop the item

- **WHEN** an item references an entity whose record cannot be resolved
- **THEN** the item is returned with no name, carrying its type and id, rather than being omitted from the feed

### Requirement: The feed filters by entity type, occurrence window, actor and action

The read SHALL accept four optional, combinable filters: entity types, an occurrence window (from and to), an
acting user, and an action code. Filters SHALL be applied by the database before any row limit, so a filtered feed
returns the most recent **matching** rows rather than the most recent rows of which some match.

Entity types SHALL be named by the same identifiers the module already uses for its modules, so a caller learns
one vocabulary. A type excluded by the filter SHALL not be queried at all.

#### Scenario: Filtering by entity type narrows the feed

- **WHEN** the feed is asked for partner and contact activity only
- **THEN** no campaign, project or task items are returned

#### Scenario: An excluded type is not queried

- **WHEN** a type is excluded by the filter
- **THEN** its log is not read

#### Scenario: The occurrence window bounds the feed

- **WHEN** a from and a to are supplied
- **THEN** only activity that occurred inside the window is returned

#### Scenario: The actor filter shows one person's activity

- **WHEN** an acting user is supplied
- **THEN** only rows stamped with that user are returned, across every log

#### Scenario: Filters combine

- **WHEN** an entity type, a window and an actor are supplied together
- **THEN** only rows satisfying all three are returned

#### Scenario: Recent non-matching rows do not hide older matching ones

- **WHEN** a log's most recent rows all fall outside the requested window and older rows fall inside it
- **THEN** the older matching rows appear in the feed

#### Scenario: No filters returns everything, newest first

- **WHEN** no filter is supplied
- **THEN** the feed returns the most recent activity from every log

### Requirement: The feed reports an exact total for the filters applied

The response SHALL carry a total count of the rows matching the filters, describing the whole feed rather than the
page, so a caller can present real paging. The total SHALL be exact rather than estimated, and SHALL be consistent
with the filters: a filter that excludes rows SHALL reduce the total.

#### Scenario: The total describes the whole feed

- **WHEN** the feed holds more rows than a page can carry
- **THEN** the total reports every matching row, not the page

#### Scenario: The total responds to filters

- **WHEN** a filter excludes some rows
- **THEN** the total reports only the rows that match

#### Scenario: An empty feed reports zero

- **WHEN** no rows match the filters
- **THEN** an empty page is returned with a total of zero, rather than an error

### Requirement: The feed is paged, and page depth is bounded

The read SHALL be paged by page number and page size, and SHALL reject a page number or size outside its declared
bounds rather than failing at query time — the `paged-query-bounds` contract.

The bound on page depth SHALL additionally account for what serving a deep page costs: the feed is merged from
several logs, and serving page `P` at size `S` requires the top `P × S` rows from each. A request deep enough to
make that cost unreasonable SHALL be refused rather than served slowly.

#### Scenario: An out-of-range page is refused

- **WHEN** a page number below one, or a page size outside the permitted range, is requested
- **THEN** the request is refused as invalid rather than answered

#### Scenario: A page beyond the permitted depth is refused

- **WHEN** a page deep enough to exceed the permitted depth is requested
- **THEN** the request is refused as invalid, naming the page number

#### Scenario: A page within the bounds is served

- **WHEN** a page inside the permitted range is requested
- **THEN** it is returned with the items belonging to that page globally, not to that page of any single log

### Requirement: The feed is gated by its own auditing permission

The endpoint SHALL require `srm:interactions.read`, and that key SHALL be declared in the module's permission
manifest so it is seeded as a system permission and covered by the permission-consistency test.

The permission is distinct from the per-resource read permissions on purpose. The feed aggregates rows describing
records a caller may not be entitled to open individually, so it SHALL be treated as an auditing right rather than
implied by any resource permission. Holding every resource read permission SHALL NOT grant the feed, and holding
the feed SHALL NOT grant any resource.

#### Scenario: Without the permission the feed is refused

- **WHEN** a caller without `srm:interactions.read` requests the feed
- **THEN** the system denies the request

#### Scenario: Resource permissions do not imply the feed

- **WHEN** a caller holds every per-resource read permission but not `srm:interactions.read`
- **THEN** the feed is still denied

#### Scenario: The key is declared in the manifest

- **WHEN** the module's permission manifest is inspected
- **THEN** `srm:interactions.read` is declared there
