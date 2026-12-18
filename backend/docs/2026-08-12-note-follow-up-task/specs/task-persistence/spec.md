# task-persistence Specification (delta)

## MODIFIED Requirements

### Requirement: Task aggregate and its stored shape

The system SHALL persist a task as an aggregate root carrying a title, an optional description, a due
date-and-time, a status, a priority, a task type reference, an assignee user id, four optional owner references,
**an optional source note reference**, and a collection of tag links, plus the central audit columns.

The title SHALL be bounded at 200 characters and the description at 2000. The due date-and-time SHALL be a
single required timestamp stored in UTC — not the separate date and time strings the legacy schema used. The
status and the priority SHALL be stored by their member name, not their ordinal, so a reordering of the
SmartEnum cannot silently reinterpret existing rows.

The **source note** reference SHALL name the note whose write created this task, and SHALL be absent on every
task created any other way. It SHALL carry a real foreign key that restricts deletion of the referenced note,
and SHALL be indexed, because a page of notes resolves its follow-ups by this column in one lookup.

It is **provenance, not ownership**. It does not participate in the exactly-one-owner rule, it does not make the
note a fifth owner kind for tasks, and it SHALL be set when the task is constructed and never afterwards. The
link is held here rather than on the note deliberately: `Note` already carries a `Guid?` naming a task — its
owner, meaning *this note is about that task* — and a second task-shaped identifier on that aggregate, meaning
the opposite direction, would sit beside the first with no structural difference between them.

Restrict-on-delete is safe in both directions: a note is soft-deleted, so retraction leaves its row in place and
the constraint never fires.

#### Scenario: A task round-trips through the database

- **WHEN** a task is persisted and read back in a new context
- **THEN** every field it was created with is unchanged, and its status and priority resolve to the same
  SmartEnum members

#### Scenario: A task created from a note round-trips with its source

- **WHEN** a task created by a note write is persisted and read back in a new context
- **THEN** its source note reference is unchanged

#### Scenario: A task created any other way has no source note

- **WHEN** a task is created through the task endpoint
- **THEN** its source note reference is absent

#### Scenario: The source note does not count as an owner

- **WHEN** a task carries a source note and exactly one of partner, campaign, project or contact
- **THEN** the aggregate accepts it, the source note playing no part in the owner rule

#### Scenario: Audit columns are stamped centrally

- **WHEN** a task is created and later modified
- **THEN** its creation and modification timestamps and the acting user are recorded without the domain setting
  them
