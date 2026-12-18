## ADDED Requirements

### Requirement: Editing a task appends a record naming what was edited

A full-replace edit of a task SHALL append exactly one `TaskActivityLog` record with action `Updated`, committed
atomically with the edit. The task's status is not editable and moves only through its own guarded transitions, so
a status change SHALL never appear in an edit record.

The description SHALL name the fields the system detected as changed, in readable form, and SHALL NOT carry any
field **value**. Field names SHALL be derived from the property identifier — separating the words and dropping a
trailing `Id` or `UserId` — rather than looked up in a table. The description SHALL name at most five fields and
summarise the remainder as a count.

#### Scenario: An edit names its changed fields

- **WHEN** a task's title and due date are changed and the command commits
- **THEN** exactly one row exists with action `Updated` and a description naming those two fields

#### Scenario: The record carries names, not values

- **WHEN** a task's title is changed
- **THEN** neither the former nor the new title appears in the record

#### Scenario: Status never appears in an edit record

- **WHEN** a task is edited
- **THEN** the description names no status field, the edit command being unable to move the status

### Requirement: A task edit that only reassigns appends no second record

The task SHALL exclude `AssigneeUserId` from the detected fields before deciding whether to record an edit, because
that field raises `TaskReassignedDomainEvent` from inside the edit itself and already appends its own row.

Detecting nothing at all writes the generic row; exclusion consuming everything writes nothing.

#### Scenario: Reassigning alone appends one row, not two

- **WHEN** an edit changes only the task's assignee
- **THEN** the log gains its reassignment row and no `Updated` row

#### Scenario: An edit detection cannot see still records the edit

- **WHEN** an edit changes only the task's tag references, which detection cannot see
- **THEN** exactly one `Updated` row is written, with a generic description naming no fields

#### Scenario: Reassigning alongside a retitle records both

- **WHEN** an edit changes the assignee and the task's title together
- **THEN** the log gains its reassignment row and an `Updated` row naming the title
