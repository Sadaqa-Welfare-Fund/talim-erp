## MODIFIED Requirements

### Requirement: The campaigns list is filtered, paged and counted

The list SHALL accept a name search and filters by status, campaign types, and a date window, SHALL return a page
defined by a page number and size ordered by name, and SHALL carry a total count reflecting the filters rather
than the page.

Ordering by name SHALL end on the campaign's identifier, per `paged-query-ordering`. A campaign name carries no
uniqueness constraint, so name alone is not a total order and two campaigns sharing one could otherwise appear
on two pages or on none.

Filtering by campaign types SHALL widen — campaigns whose type is **any** of those supplied — because a campaign
has exactly one type, so a conjunction would be unsatisfiable and empty every multi-value page.

The date window SHALL match by **overlap**: a campaign matches when its period intersects the window, each bound
applied independently. A start bound alone matches campaigns ending on or after it; an end bound alone matches
campaigns starting on or before it.

The window's bounds SHALL be calendar dates covering whole UTC days, per `list-date-windows`. The end bound
therefore matches a campaign starting at any hour of the day named, not only one starting at the exact instant
the day begins.

Archived campaigns SHALL be excluded by default and included only when the caller opts in through an
include-archived flag.

#### Scenario: Type filter widens

- **WHEN** the list is filtered by two campaign type ids
- **THEN** campaigns of either type are returned, and the result is not empty

#### Scenario: Date window matches by overlap

- **WHEN** the list is filtered by a date window
- **THEN** a campaign whose period spans the window is returned, not only those beginning or ending inside it

#### Scenario: The end bound includes campaigns starting later that day

- **WHEN** the list is filtered with an end bound naming a date
- **THEN** a campaign starting at any hour of that day is returned

#### Scenario: Two campaigns sharing a name page completely

- **WHEN** more campaigns share one name than fit on a page, and every page is requested in turn
- **THEN** each is returned exactly once across the pages

#### Scenario: Archived excluded by default

- **WHEN** the list is requested without the include-archived flag
- **THEN** no archived campaign appears

#### Scenario: Archived included on request

- **WHEN** the list is requested with the include-archived flag
- **THEN** archived campaigns appear alongside the rest

#### Scenario: Count reflects the filter, not the page

- **WHEN** a filtered list is requested with a page size smaller than the number of matches
- **THEN** the total count is the number of matching campaigns

#### Scenario: An unknown status filter is rejected

- **WHEN** the list is filtered by a status value naming no status
- **THEN** the request is rejected with a validation error
