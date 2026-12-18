## MODIFIED Requirements

### Requirement: Creating a project accepts the core and computes the code

A create SHALL require a title, a project type id, a campaign id, a partner id, a country id, a **start date**, a
priority, a currency id and an exchange rate. The **end date is optional** — an omitted end means the project is
ongoing. It SHALL accept an optional region, description, manager id, and the optional delivery goals (target
quantity, beneficiary count). A create SHALL NOT accept a status — a project is born Draft.

The referenced type, campaign, partner, country and currency ids SHALL be verified to exist in the handler,
reporting the first that fails as a validation error naming the field. The manager id SHALL NOT be validated for
existence at create — it is a bare user id. When an end date **is** supplied it SHALL NOT be earlier than the start
date. The code SHALL be generated server-side and SHALL NOT be accepted from the client.

#### Scenario: A create is born Draft

- **WHEN** a valid create is posted
- **THEN** the project's status is Draft, the create having no way to express another

#### Scenario: An ongoing project is created without an end date

- **WHEN** a create omits the end date
- **THEN** the project is created as ongoing, with a start and no end, and the code's year comes from the start

#### Scenario: Unknown campaign id rejected as a validation failure

- **WHEN** a create names a campaign id that no campaign matches
- **THEN** the request is rejected with a validation error naming the field, and nothing is persisted

#### Scenario: A supplied end before the start is rejected

- **WHEN** a create supplies an end date earlier than its start date
- **THEN** the request is rejected with a validation error and nothing is persisted

#### Scenario: Delivery goals are optional

- **WHEN** a create omits the target quantity and beneficiary count
- **THEN** the project is created with those goals unset

#### Scenario: The client cannot set the code

- **WHEN** a create includes a code value
- **THEN** the supplied code is ignored and the server-generated code is used

### Requirement: The projects list is filtered, paged and counted

The list SHALL accept a search (code and title), filters by status, priority, campaign, partner, country and
project type, and a date window, SHALL return a page ordered by a stable field, and SHALL carry a total count
reflecting the filters rather than the page.

Filtering by any single-valued reference (campaign, partner, country, type) with multiple ids SHALL widen
(membership), because a project has exactly one of each.

The date window SHALL treat an **ongoing** project (no end) as open-ended: a `from` bound ("ends on or after X")
SHALL match a project whose end is null as well as one whose end is on or after `from`. The `to` bound tests the
start and is unaffected.

#### Scenario: Filter by campaign

- **WHEN** the list is filtered by a campaign id
- **THEN** only projects under that campaign are returned

#### Scenario: An ongoing project matches a from-bounded window

- **WHEN** the list is filtered by a `from` date
- **THEN** an ongoing project (no end) is included, its open end being after any date

#### Scenario: Count reflects the filter, not the page

- **WHEN** a filtered list is requested with a page size smaller than the number of matches
- **THEN** the total count is the number of matching projects

#### Scenario: An unknown status filter is rejected

- **WHEN** the list is filtered by a status value naming no status
- **THEN** the request is rejected with a validation error
