## MODIFIED Requirements

### Requirement: The projects list is filtered, paged and counted


The list SHALL accept a search (code and title), filters by status, priority, campaign, partner, country and
project type, and a date window, SHALL return a page ordered by a stable field, and SHALL carry a total count
reflecting the filters rather than the page.

The ordering SHALL end on the project's identifier, per `paged-query-ordering`. The list orders by code, which
is uniquely constrained and therefore already a total order; the final key is required anyway, so that the
ordering rule holds without an exception that depends on reading the persistence configuration.

Filtering by any single-valued reference (campaign, partner, country, type) with multiple ids SHALL widen
(membership), because a project has exactly one of each.

The date window SHALL treat an **ongoing** project (no end) as open-ended: a `from` bound ("ends on or after X")
SHALL match a project whose end is null as well as one whose end is on or after `from`. The `to` bound tests the
start and is unaffected.

The window's bounds SHALL be calendar dates covering whole UTC days, per `list-date-windows`. The `to` bound
therefore matches a project starting at any hour of the day named, not only one starting at the exact instant
the day begins.

#### Scenario: Filter by campaign

- **WHEN** the list is filtered by a campaign id
- **THEN** only projects under that campaign are returned

#### Scenario: An ongoing project matches a from-bounded window

- **WHEN** the list is filtered by a `from` date
- **THEN** an ongoing project (no end) is included, its open end being after any date

#### Scenario: The to bound includes projects starting later that day

- **WHEN** the list is filtered with a `to` bound naming a date
- **THEN** a project starting at any hour of that day is returned

#### Scenario: Count reflects the filter, not the page

- **WHEN** a filtered list is requested with a page size smaller than the number of matches
- **THEN** the total count is the number of matching projects

#### Scenario: An unknown status filter is rejected

- **WHEN** the list is filtered by a status value naming no status
- **THEN** the request is rejected with a validation error
