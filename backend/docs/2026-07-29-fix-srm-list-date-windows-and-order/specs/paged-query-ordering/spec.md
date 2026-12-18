## ADDED Requirements

### Requirement: Every paged read has a total order

Every specification that returns a page SHALL define an ordering under which no two rows compare equal.

An ordering that can tie leaves the tied rows in no defined relative order. Because paging selects a window by
offset, the database is free to order them differently between two requests, so a row can be returned on two
consecutive pages while another is returned on none. Nothing fails: both pages are the right size, the total
count is right, and the missing row is indistinguishable from a row that does not exist.

The ordering key a read chooses for its own sake — a due date, a name, a creation instant — SHALL NOT be relied
on to be unique.

#### Scenario: Ordering by a colliding column still pages completely

- **WHEN** a paged read is ordered by a column whose value is shared by more rows than fit on one page, and
  every page is requested in turn
- **THEN** each matching row is returned exactly once across the pages

#### Scenario: Repeating a page returns the same rows

- **WHEN** the same page of a paged read is requested twice with no data changing in between
- **THEN** both requests return the same rows in the same order

### Requirement: The order terminates on the identifier

Every paged specification's ordering SHALL end with the aggregate's identifier as its final key.

This SHALL hold even where the preceding key is already unique. A rule stated as "order by a unique column, or
else end on the identifier" cannot be checked without knowing which columns are unique — knowledge that lives
in the persistence configuration, in a layer the check should not have to read, and that can lose its
uniqueness constraint in an unrelated change without the ordering noticing. The redundant final key costs a
comparison that never decides anything; the exception costs the ability to verify the rule at all.

The identifier is the primary key and is already carried by every row the page reads, so the added key
introduces no additional column read.

#### Scenario: A list ordered by a non-unique column ends on the identifier

- **WHEN** a paged specification orders by a column with no uniqueness guarantee
- **THEN** its ordering ends with the identifier

#### Scenario: A list ordered by a unique column also ends on the identifier

- **WHEN** a paged specification orders by a column that is uniquely constrained
- **THEN** its ordering still ends with the identifier, no exception being made for the guarantee

### Requirement: The ordering rule is verified by discovering the specifications

The system SHALL verify that every paged specification's ordering terminates on the identifier, and SHALL
discover the specifications to check rather than enumerating them.

Verification is necessary because this defect has no runtime signal: a missing final key is not a compile
error, not an exception, and produces pages that look correct. It is the same failure shape that let paged
reads ship with no paging bounds, and it takes the same remedy.

The verification SHALL fail if it discovers fewer specifications than expected, so that a change to how
specifications are found cannot make every assertion vacuously true by matching nothing.

#### Scenario: A specification with no final identifier key fails verification

- **WHEN** a paged specification's ordering ends on a key other than the identifier
- **THEN** verification fails and names that specification

#### Scenario: A newly added paged read is covered automatically

- **WHEN** a new paged specification is introduced
- **THEN** it is discovered by the verification without any change to the verification itself

#### Scenario: Discovering nothing fails rather than passing

- **WHEN** the discovery mechanism matches fewer specifications than the known count
- **THEN** verification fails, rather than passing on an empty set

#### Scenario: A conforming set passes

- **WHEN** every discovered paged specification's ordering ends on the identifier
- **THEN** verification passes
