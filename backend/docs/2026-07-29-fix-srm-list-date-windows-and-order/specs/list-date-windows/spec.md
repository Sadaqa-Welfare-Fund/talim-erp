## ADDED Requirements

### Requirement: A date-range filter takes dates, not instants

Every date-range filter on an SRM read SHALL accept calendar dates, not timestamps. The parameters SHALL be
typed as dates on the endpoint, on the query, and on the specification, and an ISO date (`YYYY-MM-DD`) SHALL be
the accepted form.

A value carrying a time component SHALL be rejected with a validation error rather than truncated, coerced, or
partially honoured. A filter that quietly reinterprets its input cannot be distinguished by the caller from one
that honoured it, and the wrong rows come back looking like the right ones.

This governs every date-range filter in the module: the tasks due window, the notes written window, and the
project and campaign period windows.

#### Scenario: A plain date is accepted

- **WHEN** a list is requested with a date-range bound expressed as `YYYY-MM-DD`
- **THEN** the request is accepted and the bound is applied

#### Scenario: A timestamp is rejected

- **WHEN** a list is requested with a date-range bound carrying a time component
- **THEN** the request is rejected with a validation error naming the field, rather than being silently
  truncated to a date or applied as an instant

### Requirement: A date window covers whole days, half-open at the top

A date-range filter SHALL select every record falling anywhere within the named days, inclusive of both the
first and the last.

The lower bound SHALL be the instant at the start of the named day and SHALL be compared inclusively. The upper
bound SHALL be the instant at the start of the day *after* the one named, and SHALL be compared exclusively —
so the window is `[from 00:00:00, to+1day 00:00:00)`.

The upper bound SHALL NOT be expressed as the last representable instant of the named day. Such a bound depends
on the stored column's precision, and a value finer than the bound's own resolution falls outside a window that
was meant to contain it.

A bound that is omitted SHALL leave that side unbounded. Both bounds omitted SHALL apply no date filter at all.

#### Scenario: A single-day window returns that day

- **WHEN** a list is filtered with the same date on both bounds
- **THEN** every record falling anywhere within that day is returned, including records timestamped late in the
  day, rather than only those at the exact start of it

#### Scenario: The last named day is included whole

- **WHEN** a list is filtered with an upper bound date
- **THEN** a record timestamped in the final moments of that day is returned

#### Scenario: The day after the window is excluded

- **WHEN** a list is filtered with an upper bound date
- **THEN** a record timestamped at the very start of the following day is not returned

#### Scenario: One bound leaves the other side open

- **WHEN** a list is filtered with only a lower bound
- **THEN** every record on or after the start of that day is returned, with no upper limit applied

#### Scenario: No bounds applies no filter

- **WHEN** a list is requested with neither bound
- **THEN** no date predicate is applied and the result is unrestricted by date

### Requirement: The days are UTC days

A date-range filter SHALL interpret each named date as a UTC day. The API SHALL NOT accept a timezone with the
bound and SHALL NOT infer one from the caller, the request, or the host.

This is a stated behaviour, not an omission. A caller in a non-UTC timezone asking for "today" receives a
window offset from their own day by their offset from UTC. Interpreting the date in the host's local time was
rejected because it makes the same request return different rows depending on where the process runs — a
property no test on a single machine can observe.

#### Scenario: The same request returns the same rows on any host

- **WHEN** the same date-range request is served by processes running in different host timezones
- **THEN** both return the same rows, the window having been resolved in UTC in each

### Requirement: The window expansion is expressed once

The conversion from a named date to the instants bounding it SHALL exist in one shared place and SHALL be
called by every filter that needs it. A specification SHALL NOT construct its own day boundaries inline.

Four specifications independently expressed this same intent and four got it wrong the same way. Restating the
corrected arithmetic once per specification reproduces that failure mode with better starting values.

The expansion SHALL be pure date arithmetic over framework types, so that a specification calling it acquires
no infrastructure dependency.

#### Scenario: Every date filter resolves its window through the shared expansion

- **WHEN** a specification applies a date-range filter
- **THEN** it obtains its bounding instants from the shared expansion rather than constructing them itself

#### Scenario: A new date filter inherits the semantics

- **WHEN** a new read introduces a date-range filter through the shared expansion
- **THEN** it covers whole UTC days with a half-open upper bound without restating the rule
