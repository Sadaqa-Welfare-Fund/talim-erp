## ADDED Requirements

### Requirement: Every SRM activity log is readable across parents

Each SRM activity log SHALL offer a read that returns its most recent rows regardless of which parent they
belong to, ordered by `OccurredOnUtc` descending. The five logs — partner, contact, campaign, project and task —
SHALL offer this read under one shape, so a caller composing them writes the same call five times rather than
five different ones.

The existing per-parent reads SHALL be unaffected: this is a second way to read the same rows, not a replacement.

#### Scenario: Rows from several parents come back together

- **WHEN** a log holds rows for three different parents and the cross-parent read is asked for
- **THEN** rows from all three are returned, newest first

#### Scenario: The per-parent read still answers as before

- **WHEN** a partner's own activity is requested
- **THEN** it returns only that partner's rows, exactly as it did before this read existed

### Requirement: The cross-parent read takes a row count, not a page number

The read SHALL accept the maximum number of rows to return and SHALL NOT accept a page number. A caller merging
several logs into one global page needs the top `pageNumber × pageSize` rows from **each** log, because a row
that is ninth in its own log can still be first globally. Paging each log independently and concatenating the
pages would answer a different question and produce a merge that silently omits rows.

#### Scenario: The read is bounded by the requested count

- **WHEN** a log holds fifty rows and the read asks for twenty
- **THEN** exactly the twenty most recent are returned

#### Scenario: A log with fewer rows than asked for returns what it has

- **WHEN** a log holds three rows and the read asks for twenty
- **THEN** three rows are returned and the read does not fail

### Requirement: The cross-parent read is ordered so a merge is deterministic

The read SHALL order by `OccurredOnUtc` descending and SHALL break ties on the row id, descending — the ordering
the per-parent reads already use. Rows written inside one transaction carry an identical `OccurredOnUtc`, so
without the tiebreak their relative order is undefined and a merged, offset-paged feed can show one row on two
pages while another never appears.

#### Scenario: Rows sharing a timestamp have a defined order

- **WHEN** several rows were written in one transaction and therefore share an `OccurredOnUtc`
- **THEN** the read returns them in a stable order, and repeating the read returns the same order

### Requirement: The cross-parent read accepts a common set of filters

The read SHALL accept, all optional: an occurrence window (from and to), an acting user, and an action code.
Filters SHALL be applied by the database rather than after the rows are returned, so a bounded read returns the
most recent rows **that match** rather than the most recent rows of which some match.

The filters SHALL be declared once and shared by the five logs. Five copies of the same shape would drift, and a
feed composing logs that filter differently reports a total that describes nothing.

#### Scenario: The occurrence window bounds the result

- **WHEN** the read is given a from and a to
- **THEN** only rows whose `OccurredOnUtc` falls inside the window are returned

#### Scenario: The actor filter selects by the audit stamp

- **WHEN** the read is given an acting user
- **THEN** only rows stamped with that user are returned

#### Scenario: The action filter selects by the action code

- **WHEN** the read is given an action code
- **THEN** only rows carrying that action are returned

#### Scenario: Filtering happens before the row limit applies

- **WHEN** a log's twenty most recent rows are all outside the requested window, and older rows fall inside it
- **THEN** the read returns the matching older rows rather than an empty result

#### Scenario: No filters returns the most recent rows

- **WHEN** the read is given no filters
- **THEN** the most recent rows of that log are returned, up to the requested count

### Requirement: The cross-parent read reports an exact count under the same filters

Each log SHALL offer a count of the rows matching the read's filters, unaffected by the requested row count. A
caller composing several logs SHALL be able to report an exact total by summing them, without fetching every row.

#### Scenario: The count ignores the row limit

- **WHEN** a log holds fifty matching rows and the read asks for twenty
- **THEN** the count reports fifty

#### Scenario: The count honours the filters

- **WHEN** a filter excludes some of a log's rows
- **THEN** the count reports only the rows that match

### Requirement: The cross-parent ordering is served by an index

Each activity-log table SHALL carry an index on its occurrence time and row id, descending, so an unfiltered
ordering does not sequentially scan the table and sort it. The existing composite index leads with the parent id
and cannot serve an ordering that has no parent to filter by.

#### Scenario: The ordering does not depend on a table scan

- **WHEN** a cross-parent read is executed against a populated log
- **THEN** the database serves the ordering from an index rather than sorting the whole table
