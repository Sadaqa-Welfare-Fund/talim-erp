## ADDED Requirements

### Requirement: The partner list can be sorted

The partner list SHALL accept a sort field and a sort direction. The sort field SHALL be drawn from a
closed set — the partner's name and its assessment score — and a value outside that set SHALL fall through to
the default order rather than failing the request: a client naming a field the server does not offer is served
a sensible page, not a 500.

The default, applied when no sort is named, SHALL be name ascending — the order the list had before sorting
existed, so an existing caller is unaffected.

Every ordering SHALL end on a key that cannot tie, as `paged-query-ordering` requires: two partners sharing a
name or a score must still have a defined relative order, or a page boundary between them repeats one row and
drops another.

#### Scenario: Default order is unchanged

- **WHEN** a caller requests the partner list without naming a sort
- **THEN** the partners come back ordered by name ascending

#### Scenario: Sorting by assessment score

- **WHEN** a caller sorts by assessment score descending
- **THEN** the partners come back from highest score to lowest

#### Scenario: An unknown sort field falls back

- **WHEN** a caller names a sort field the list does not offer
- **THEN** the system returns the default order rather than an error

#### Scenario: Tied rows page consistently

- **WHEN** several partners share the same score and the list is paged across them
- **THEN** each appears on exactly one page, and none is repeated or skipped

### Requirement: Unrated partners sort last regardless of direction

A partner with no assessment score SHALL appear after every partner that has one, whether the sort is ascending
or descending. Absent is not a low score and SHALL NOT be ordered as one, and it is not a high score either.

#### Scenario: Unrated partners are last when sorting descending

- **WHEN** a caller sorts by assessment score descending and some partners have no score
- **THEN** the partners with scores come first, highest to lowest, and the unrated ones follow

#### Scenario: Unrated partners are last when sorting ascending

- **WHEN** a caller sorts by assessment score ascending and some partners have no score
- **THEN** the partners with scores come first, lowest to highest, and the unrated ones follow

#### Scenario: A page of unrated partners is still ordered

- **WHEN** the unrated partners span more than one page
- **THEN** their relative order is defined and stable across requests
