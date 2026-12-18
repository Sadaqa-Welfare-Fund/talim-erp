> **Updated 2026-07-31 to describe the system as it is now, not as this change left it.**
> Three later changes moved the rules below: `add-note-task-reference` made a task a fifth owner,
> `require-exactly-one-owner-on-note-and-task` made naming an owner mandatory, and
> `derive-note-author-from-current-user` took the author out of the payload. This file was rewritten in place
> rather than left as a record of 2026-07-29 — read it as current documentation. The point-in-time record of what
> this change originally shipped is `openspec/changes/archive/2026-07-29-add-srm-notes`.

## ADDED Requirements

### Requirement: Write a note

The system SHALL allow an authorized user to write a note, requiring `srm:notes.manage`. The request SHALL carry
a body and **exactly one** owner reference — a partner, a campaign, a project, a contact or a task.

The author SHALL be taken from the authenticated request, never from the payload. A note SHALL be attributed to
the user making the call and to no one else; the write surface SHALL offer no way to name a different author. A
caller who cannot be resolved to a local user SHALL be rejected with a validation error naming the author rather
than having a note written under no one.

The body SHALL be required and bounded. The author SHALL be verified to name an **active** user, and the owner id
supplied SHALL be verified to exist; an unknown reference SHALL be reported as a validation error naming the
offending field. A note referencing no owner SHALL be rejected, and so SHALL one referencing more than one.

A task SHALL be an owner on the same terms as the other four, not in addition to them: a note naming a task SHALL
NOT also name that task's partner, campaign, project or contact. The task already carries its own owner
references, so the note storing them again could only produce two records that disagree.

#### Scenario: Writing a note against a partner

- **WHEN** an authorized user submits a body and a partner id
- **THEN** the system persists the note attributed to that caller and returns it with the author and the partner
  named

#### Scenario: Writing a note against a task

- **WHEN** an authorized user submits a body and a task id
- **THEN** the system persists the note attributed to that caller and returns it with the author and the task
  named

#### Scenario: The author cannot be named by the caller

- **WHEN** a client attempts to write a note attributed to somebody other than the calling user
- **THEN** no such field is offered, and the note is attributed to the caller

#### Scenario: A caller with no local user is rejected

- **WHEN** an authenticated caller who resolves to no mirrored local user writes a note
- **THEN** the system rejects the request with a validation error naming the author, and writes nothing

#### Scenario: A note with no owner reference is rejected

- **WHEN** an authorized user submits a body with no owner reference
- **THEN** the system rejects the request with a validation error and writes nothing

#### Scenario: More than one owner reference is rejected

- **WHEN** an authorized user submits both a partner id and a project id
- **THEN** the system rejects the request with a validation error and writes nothing

#### Scenario: A task alongside another owner is rejected

- **WHEN** an authorized user submits both a task id and a partner id
- **THEN** the system rejects the request with a validation error and writes nothing, the task being an
  alternative to the other owners rather than an addition to them

#### Scenario: An empty body is rejected

- **WHEN** an authorized user submits a blank body, or one longer than the bound
- **THEN** the system rejects the request with a validation error and writes nothing

#### Scenario: An author that is not an active user is rejected

- **WHEN** the calling user resolves to a local user that has since been deactivated
- **THEN** the system rejects the request with a validation error naming the author, and writes nothing

#### Scenario: An unknown owner is rejected

- **WHEN** an authorized user submits an owner id that does not exist
- **THEN** the system rejects the request with a validation error naming that reference, and writes nothing

#### Scenario: An unknown task is rejected

- **WHEN** an authorized user submits a task id that names no task
- **THEN** the system rejects the request with a validation error naming the task, and writes nothing

### Requirement: A note's text can never be changed

The system SHALL offer no way to alter a note after it is written. There SHALL be no update operation on a note.

Correcting a note means retracting it and writing another, so a reader can trust that what a note says is what
was said.

#### Scenario: There is no edit surface

- **WHEN** a client looks for a way to change an existing note's body, author or owner reference
- **THEN** none is offered

### Requirement: Read notes

The system SHALL return a paged list of notes, requiring `srm:notes.read`, newest first. Each row SHALL carry the
note whole — its body, its author as `{ id, name }`, whichever owner reference is set as `{ id, name }`, and its
audit metadata.

There SHALL be no separate single-note read: a note is small enough that the list returns it complete, and a
second surface would only duplicate it.

The list SHALL accept optional filters: a free-text search over the body; author user ids; partner, campaign,
project, contact and **task** ids; and a written-date window. The response SHALL carry the page number, page size,
total count and total pages, and the total SHALL reflect the same filters as the page.

The written-date window SHALL take calendar dates and cover whole UTC days: a window naming a single day returns
every note written at any hour of it. The ordering — newest first — SHALL end on the note's identifier, because
two notes written in the same instant would otherwise have no defined relative order across pages.

Every owner filter SHALL widen across the ids supplied — notes whose owner is **any** of them — because a note has
exactly one owner, so a conjunction would be unsatisfiable and would empty every multi-value page.

A note owned by a task SHALL be reachable by filtering on that task. It SHALL NOT be returned by a filter on the
task's own partner, campaign, project or contact: the note names the task, and nothing else.

#### Scenario: Reading a partner's notes

- **WHEN** an authorized user lists notes filtered to a partner
- **THEN** the system returns that partner's notes, newest first, each carrying its body and its named references

#### Scenario: Reading a task's notes

- **WHEN** an authorized user lists notes filtered to a task
- **THEN** the system returns the notes written against that task, newest first, each carrying the task as its
  id and name

#### Scenario: A task's notes are not returned by its partner's filter

- **WHEN** a note is written against a task that belongs to a partner, and the list is filtered to that partner
- **THEN** the note is not returned, its owner being the task rather than the partner

#### Scenario: A one-day written window returns that whole day

- **WHEN** the list is filtered with the same date as both the start and the end of the written-date window
- **THEN** every note written at any hour of that day is returned, not only one written at the exact start of it

#### Scenario: Reading one's own notes

- **WHEN** an authorized user lists notes filtered to their own author id
- **THEN** the system returns only the notes they wrote

#### Scenario: Searching the body

- **WHEN** an authorized user lists notes with a search term
- **THEN** the system returns the notes whose body contains the term, case-insensitively

#### Scenario: The total reflects the filter

- **WHEN** a filtered list is requested with a page size smaller than the number of matches
- **THEN** the reported total counts the matching notes, not every note

#### Scenario: A note carries its author named

- **WHEN** an authorized user lists notes
- **THEN** each note's author is carried as its id and name, so the list renders without a second call

### Requirement: Only a note's author may retract it

The system SHALL allow a note to be retracted, requiring `srm:notes.manage`. A retraction SHALL be refused
unless the requesting user is the note's author.

The refusal SHALL be reported as forbidden rather than not-found: the caller can already see the note in the
list, so concealing its existence gains nothing and makes the error harder to read.

The acting user SHALL be taken from the request context, never from the payload.

#### Scenario: An author retracts their own note

- **WHEN** the author of a note retracts it
- **THEN** the system accepts the retraction and returns no content

#### Scenario: Someone else's note cannot be retracted

- **WHEN** an authorized user retracts a note written by somebody else
- **THEN** the system refuses it as forbidden, and the note is unchanged

#### Scenario: Retracting a note that does not exist

- **WHEN** an authorized user retracts a note id that does not exist
- **THEN** the system returns a not-found result

#### Scenario: Retracting an already-retracted note

- **WHEN** an authorized user retracts a note that has already been retracted
- **THEN** the system returns a not-found result, a retracted note being one that no longer exists

### Requirement: A retracted note is gone from every read

Once retracted, a note SHALL NOT appear in any list, under any filter. The system SHALL offer no way to read a
retracted note and no way to restore one.

Who retracted a note SHALL NOT be exposed. Only its author may retract it, so the answer would always be the
author.

#### Scenario: A retracted note leaves the list

- **WHEN** a note is retracted and the list is requested again
- **THEN** the note is absent

#### Scenario: No filter reveals a retracted note

- **WHEN** the list is requested filtered to the author, the owner, or a term matching the retracted body
- **THEN** the note is still absent

#### Scenario: The total drops with the note

- **WHEN** a note is retracted and a list that previously counted it is requested again
- **THEN** the reported total no longer counts it

### Requirement: Note endpoints are permission-gated

Reads SHALL require `srm:notes.read` and writes SHALL require `srm:notes.manage`. Both keys SHALL be declared in
the SRM module's permission manifest so the reconciler seeds them as system permissions.

#### Scenario: A caller without the read permission

- **WHEN** a caller lacking `srm:notes.read` lists notes
- **THEN** the request is refused

#### Scenario: A caller without the manage permission

- **WHEN** a caller lacking `srm:notes.manage` writes or retracts a note
- **THEN** the request is refused
