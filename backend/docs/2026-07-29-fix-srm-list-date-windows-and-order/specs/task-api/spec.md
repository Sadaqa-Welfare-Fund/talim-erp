## MODIFIED Requirements

### Requirement: List tasks

The system SHALL return a paged list of tasks, requiring `srm:tasks.read`, ordered by due date ascending. Each
row SHALL carry the same fields as the single read — including the **description**, in full and untruncated —
with its named references and its derived overdue flag. The response SHALL carry the page number, page size,
total count and total pages, and the total SHALL reflect the same filters as the page.

The due-date ordering SHALL end on the task's identifier, per `paged-query-ordering`. Due dates collide as a
matter of course — work is routinely due at the close of the same day — so due date alone is not a total order
and tied tasks could otherwise appear on two pages or on none.

The list SHALL accept optional filters: a free-text search over the title; status; priority; assignee user ids;
task type ids; partner, campaign, project and contact ids; a due-date window; tag ids; and an `overdueOnly`
flag. An unknown status or priority name SHALL be rejected with a validation error naming the offending value.

The due-date window SHALL take calendar dates and cover whole UTC days, per `list-date-windows`: a window
naming a single day returns every task due at any hour of it, which is what "due today" means. The
`overdueOnly` flag is unaffected — it compares against the current instant, where a day boundary would be the
wrong question.

#### Scenario: Default listing

- **WHEN** an authorized user requests the list without filters
- **THEN** the system returns the first page ordered by due date ascending, with the total count of all tasks

#### Scenario: A row carries its description

- **WHEN** an authorized user lists tasks and one of them has a description
- **THEN** that row carries the description in full, exactly as the single read returns it

#### Scenario: A row with no description

- **WHEN** an authorized user lists tasks and one of them has no description
- **THEN** that row carries no description rather than an empty string

#### Scenario: Filtering to overdue only

- **WHEN** an authorized user requests the list with `overdueOnly`
- **THEN** the system returns only tasks past their due date whose status is neither `Completed` nor
  `Cancelled`, and the total count reflects that filter

#### Scenario: Tasks due today are returned by a one-day window

- **WHEN** an authorized user filters the list with today's date as both the start and the end of the due-date
  window
- **THEN** every task due at any hour of today is returned, rather than only one due at the exact start of the
  day

#### Scenario: Tasks sharing a due date page completely

- **WHEN** more tasks share one due date than fit on a page, and every page is requested in turn
- **THEN** each is returned exactly once across the pages
