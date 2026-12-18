## ADDED Requirements

### Requirement: Every paged read bounds its paging input

Every read that returns a page SHALL reject paging input outside the accepted range before the query
reaches its specification. `pageNumber` SHALL be at least `1`. `pageSize` SHALL be between `1` and `100`
inclusive. A request violating either bound SHALL be rejected with a validation error naming the offending
field, and SHALL NOT execute the underlying query.

This governs the four list reads (partners, contacts, campaigns, projects) and the four activity reads
(partner, project, contact, campaign) uniformly. A paged read SHALL NOT define its own ceiling.

#### Scenario: A page size above the ceiling is rejected

- **WHEN** a paged read is requested with a `pageSize` greater than `100`
- **THEN** the request is rejected with a validation error and no rows are read

#### Scenario: A zero page size is rejected

- **WHEN** a paged read is requested with a `pageSize` of `0`
- **THEN** the request is rejected with a validation error naming the field, rather than reaching the
  page-result construction and failing there as a server error

#### Scenario: A negative page size is rejected

- **WHEN** a paged read is requested with a negative `pageSize`
- **THEN** the request is rejected with a validation error rather than failing at query time

#### Scenario: A page number below one is rejected

- **WHEN** a paged read is requested with a `pageNumber` of `0` or less
- **THEN** the request is rejected with a validation error

#### Scenario: Paging inside the bounds is unaffected

- **WHEN** a paged read is requested with a `pageNumber` of at least `1` and a `pageSize` between `1`
  and `100`
- **THEN** the read executes and returns its page as before

#### Scenario: Omitted paging falls back to the defaults

- **WHEN** a paged read is requested without `pageNumber` or `pageSize`
- **THEN** the read applies page `1` with a size of `20` and is not rejected

### Requirement: A paging offset that would overflow is rejected

A paged read SHALL reject any `pageNumber` and `pageSize` combination whose offset would exceed
`int.MaxValue`, with a validation error naming the page number. A paged read computes its offset as
`(pageNumber - 1) * pageSize` in 32-bit arithmetic, so an unchecked combination would wrap to a negative
offset and fail at query time. The check itself SHALL be computed in a width that cannot overflow.

#### Scenario: An overflowing page combination is rejected

- **WHEN** a paged read is requested with a `pageNumber` and `pageSize` whose product exceeds the 32-bit
  offset range
- **THEN** the request is rejected with a validation error and the query is never executed

#### Scenario: The largest representable offset is accepted

- **WHEN** a paged read is requested with a combination whose offset is within the 32-bit range
- **THEN** the request is accepted

### Requirement: The API enforces the bounds without relying on its callers

The API SHALL treat every paged request as arbitrary input and SHALL enforce the bounds server-side, without
depending on any client to clamp, sanitise, or pre-validate paging parameters. A caller sending
out-of-bounds paging SHALL receive a validation error rather than a widened page.

#### Scenario: An out-of-bounds request from any caller is rejected

- **WHEN** a paged read receives out-of-bounds paging, regardless of which client sent it
- **THEN** the request is rejected with a validation error and no rows are read

### Requirement: Every paged query is proven to enforce the bounds

The system SHALL verify, for every paged query type, that the bounds are actually enforced — not merely that
a validator is present. The validation pipeline forwards a request unchecked when no validator is registered
for it, so neither a missing validator nor a validator carrying the wrong bounds can surface at runtime. The
verification SHALL discover paged query types rather than enumerating them by hand, so that a newly added
paged read is covered without anyone remembering to add it.

#### Scenario: A paged query with no validator fails verification

- **WHEN** a paged query type exists with no registered validator
- **THEN** verification fails and names that query type

#### Scenario: A paged query with incorrect bounds fails verification

- **WHEN** a paged query type has a validator that accepts a `pageSize` above `100` or a `pageNumber`
  below `1`
- **THEN** verification fails and names that query type

#### Scenario: A newly added paged read is covered automatically

- **WHEN** a new paged query type is introduced
- **THEN** it is discovered by the verification without any change to the verification itself

#### Scenario: A fully conforming set passes

- **WHEN** every paged query type rejects every out-of-bounds combination
- **THEN** verification passes
