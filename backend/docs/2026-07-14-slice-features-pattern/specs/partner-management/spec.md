## MODIFIED Requirements

### Requirement: List partners

The system SHALL list partners in a paged fashion, with a total record count, allowing filtering by search text and by status. The search on name MUST be case-insensitive. The total count MUST reflect the filter and MUST NOT be reduced by the page window; the page query and the count query MUST apply the same filter. A page request whose offset (`(pageNumber - 1) * pageSize`) cannot be represented as a non-negative 32-bit integer SHALL be rejected with a `400` validation error before the query executes, rather than surfacing a server error.

#### Scenario: Paged listing

- **WHEN** a user with the `srm:partners.read` permission calls `GET /api/partners?pageNumber=1&pageSize=20`
- **THEN** the system responds `200` with the partners page and the total record count matching the filter

#### Scenario: Filter by status

- **WHEN** the listing includes a `status` filter
- **THEN** the result contains only partners in that status, and the total reflects only the filtered records

#### Scenario: Case-insensitive name search

- **WHEN** the search text differs only in case from a partner's name (e.g. `search=acme` and the partner is named "Acme Relief")
- **THEN** the partner is included in the result

#### Scenario: Total reflects the filter, not the page

- **WHEN** the filtered set has more records than one page (e.g. 5 matches with `pageSize=2`)
- **THEN** the total is the full filtered count (5), while the page contains at most `pageSize` items — the count query applies the same filter as the page query without the page window

#### Scenario: Page range too large is rejected

- **WHEN** a request supplies a `pageNumber`/`pageSize` combination whose offset would overflow a 32-bit integer (e.g. `pageNumber=21474838&pageSize=100`)
- **THEN** the system responds `400` with a validation error and does not execute the query
