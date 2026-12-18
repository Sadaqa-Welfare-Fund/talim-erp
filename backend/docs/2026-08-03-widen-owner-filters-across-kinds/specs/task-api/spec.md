## MODIFIED Requirements

### Requirement: List tasks

The system SHALL return a paged list of tasks, requiring `srm:tasks.read`, ordered by due date ascending. Each
row SHALL carry the same fields as the single read — including the **description**, in full and untruncated —
with its named references and its derived overdue flag, plus the blocked flag. The block and cancellation
detail (reason, actor, timestamps) stays off the row: it is paperwork a list does not show. The response SHALL
carry the page number, page size, total count and total pages, and the total SHALL reflect the same filters as
the page.

The list SHALL accept optional filters: a free-text search over the title; status; priority; assignee user ids;
task type ids; partner, campaign, project and contact ids; a due-date window; tag ids; an `overdueOnly` flag;
and a **blocked** flag. An unknown status or priority name SHALL be rejected with a validation error naming the
offending value.

The four owner filters SHALL widen across the ids supplied **and across the kinds named**. A task names exactly
one owner, so requiring a partner id **and** a contact id asks for a task with two owners, which no task can
have — a conjunction there is unsatisfiable by construction and returns nothing for any data. Naming more than
one owner kind SHALL therefore return the tasks matching **any** of the kinds named. The widening SHALL cover
only the owner filters that carry ids.

Every other filter SHALL continue to narrow, and SHALL narrow the owner group as a whole rather than joining
it: status, priority, assignee ids, task type ids, the due-date window, `overdueOnly` and `blocked` are each
satisfiable alongside any owner, so a conjunction there is meaningful. Tag ids keep their own semantics —
they narrow **within** the filter as well, a task being required to carry every tag named, because tags are a
link table rather than a single-valued column.

#### Scenario: Default listing

- **WHEN** an authorized user requests the list without filters
- **THEN** the system returns the first page ordered by due date ascending, with the total count of all tasks

#### Scenario: A row carries its description but not the block detail

- **WHEN** an authorized user lists tasks and one of them is blocked with a reason and has a description
- **THEN** that row carries the description in full and reports the task as blocked, and carries neither the
  block reason nor its actor or timestamp

#### Scenario: Filtering to overdue only

- **WHEN** an authorized user requests the list with `overdueOnly`
- **THEN** the system returns only tasks past their due date whose status is neither `Completed` nor
  `Cancelled`, and the total count reflects that filter

#### Scenario: Filtering to blocked only

- **WHEN** an authorized user requests the list filtered to blocked
- **THEN** the system returns only the blocked tasks, whatever their status

#### Scenario: Overdue and blocked are independent filters

- **WHEN** an authorized user requests the list with both the overdue and the blocked filter
- **THEN** the system returns the tasks that are both, neither filter excluding the other

#### Scenario: Multiple assignees widen the result

- **WHEN** an authorized user requests the list with two assignee user ids
- **THEN** the system returns the tasks assigned to either of them

#### Scenario: Two owner kinds widen the result

- **WHEN** an authorized user requests the list with a partner id and a contact id together
- **THEN** the system returns the tasks owned by that partner and the tasks owned by that contact, and the
  result is not empty merely because the two kinds were named together

#### Scenario: A single owner kind is unchanged

- **WHEN** the list is filtered by one owner kind alone
- **THEN** the result is exactly what that filter returned before owner kinds widened across each other

#### Scenario: Status narrows the widened owner group

- **WHEN** the list is filtered by a partner id, a project id and a status
- **THEN** only tasks in that status are returned, drawn from those owned by either the partner or the project

#### Scenario: Multiple tags narrow the result

- **WHEN** an authorized user requests the list with two tag ids
- **THEN** the system returns only the tasks carrying **both** tags

#### Scenario: Tags keep narrowing while owners widen

- **WHEN** the list is filtered by two owner kinds and two tag ids
- **THEN** the system returns the tasks owned by either kind that carry **both** tags

#### Scenario: An unknown status name is rejected

- **WHEN** an authorized user requests the list with a status that names no member of the task lifecycle
- **THEN** the system rejects the request with a validation error naming the offending value

#### Scenario: Searching matches the title

- **WHEN** an authorized user requests the list with a search term
- **THEN** the system returns the tasks whose title contains the term, case-insensitively
