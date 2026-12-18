> **Updated 2026-07-30 to describe the system as it is now, not as this change left it.**
> Two later changes moved the rules below: `add-note-task-reference` made a task a fifth owner, and
> `require-exactly-one-owner-on-note-and-task` made naming an owner mandatory. This file was rewritten in place
> rather than left as a record of 2026-07-29 — read it as current documentation. The point-in-time record of what
> this change originally shipped is `openspec/changes/archive/2026-07-29-add-srm-notes`.

## ADDED Requirements

### Requirement: Note aggregate and its stored shape

The system SHALL persist a note as an aggregate root carrying a body, an author user id, five owner reference
columns of which exactly one is set, and the central audit columns.

The body SHALL be bounded at 2000 characters. The author SHALL be a required identifier carrying **no** foreign
key — it names a user in another module — and SHALL be a field of the aggregate rather than a reading of the
audit column, so authorship is an invariant the domain enforces rather than a trace of who saved the row.

A note SHALL carry no title, no category, no rating and no follow-up.

#### Scenario: A note round-trips through the database

- **WHEN** a note is persisted and read back in a new context
- **THEN** its body, author and owner reference are unchanged

#### Scenario: A note cannot exist without an author

- **WHEN** a note is constructed with no author
- **THEN** the aggregate refuses it

#### Scenario: A note cannot exist without a body

- **WHEN** a note is constructed with a blank body
- **THEN** the aggregate refuses it

#### Scenario: Audit columns are stamped centrally

- **WHEN** a note is written
- **THEN** its creation timestamp and the acting user are recorded without the domain setting them

### Requirement: A note has exactly one owner

A note SHALL reference exactly one of a partner, a campaign, a project, a contact or a task. A note referencing
none of them SHALL be refused, and so SHALL a note referencing more than one. Both halves SHALL be enforced by
the aggregate itself, so neither can be bypassed by a caller that skips validation.

A note records something observed about something. It is only ever read from its owner's detail screen, so a note
with no owner would be written once and reachable from nowhere afterwards — storing it would be indistinguishable
from losing it. The legacy schema allowed the orphan and the product never grew a place to show it.

A task SHALL be an owner on the same terms as the other four, not in addition to them: a note naming a task SHALL
NOT also name that task's partner, campaign, project or contact. Because a task itself names exactly one of the
four, naming a task transitively names a partner, a campaign, a project or a contact.

An empty identifier SHALL NOT count as a reference — a payload carrying only empty identifiers names no owner.

Each owner reference SHALL carry a real foreign key that restricts deletion of the referenced row, and each SHALL
be indexed so a per-owner listing is cheap. This SHALL hold for the task reference on the same terms as the other
four, whether or not an operation that would delete a task exists today.

The invariant SHALL NOT be expressed as a database check constraint. "Exactly one of five columns is non-null"
has no column-level expression, and this module keeps its invariants in the domain rather than the schema.

#### Scenario: A note with a single owner is accepted

- **WHEN** a note is written referencing only a contact
- **THEN** it is persisted with that contact and the other four references absent

#### Scenario: A note owned by a task is accepted

- **WHEN** a note is written referencing only a task
- **THEN** it is persisted with that task and the other four references absent

#### Scenario: A note with no owner is refused by the domain

- **WHEN** a note is constructed with none of the five owner references set
- **THEN** the aggregate refuses it

#### Scenario: A note with two owners is refused by the domain

- **WHEN** a note is constructed with both a partner and a campaign
- **THEN** the aggregate refuses it

#### Scenario: A note naming a task and another owner is refused by the domain

- **WHEN** a note is constructed with both a task and a project
- **THEN** the aggregate refuses it

#### Scenario: Empty identifiers alone are refused as no owner

- **WHEN** a note is constructed with every owner reference set to an empty identifier
- **THEN** the aggregate refuses it

#### Scenario: An owner cannot be deleted out from under a note

- **WHEN** deletion is attempted on a project that a note references
- **THEN** the database refuses it

#### Scenario: A task cannot be deleted out from under a note

- **WHEN** deletion is attempted on a task that a note references
- **THEN** the database refuses it

### Requirement: Retraction hides the note without destroying it

Retracting a note SHALL mark it deleted rather than removing the row: the record survives in storage while
leaving every read.

The system SHALL NOT issue a database delete for a note. Hiding SHALL be automatic rather than something each
query repeats — a query that does not ask for retracted notes SHALL NOT return them without saying so. It is
applied centrally to every soft-deletable entity rather than declared per configuration.

The moment of retraction and the user who performed it SHALL be recorded on the row, and SHALL NOT be exposed
through the API.

#### Scenario: The row survives a retraction

- **WHEN** a note is retracted
- **THEN** its row is still present in storage, marked deleted, carrying when and by whom

#### Scenario: A retracted note is excluded without the query asking

- **WHEN** a query for notes is issued that says nothing about retraction
- **THEN** retracted notes are absent from its results

#### Scenario: Retraction is idempotent at the aggregate

- **WHEN** a note that is already marked deleted is marked deleted again
- **THEN** the original retraction moment and user are unchanged

### Requirement: A note is loaded through a query, not a key lookup

Loading a note by id — the read a retraction performs before checking authorship — SHALL go through a query so
that the exclusion of retracted notes applies to it.

A key lookup that could consult tracked state before querying SHALL NOT be the path a retraction depends on:
whether a retracted note comes back from it is a property of the persistence framework, and the answer this
capability requires is that it does not.

#### Scenario: A retracted note cannot be loaded by id

- **WHEN** a note is retracted and then loaded by its id
- **THEN** nothing is returned

#### Scenario: A live note loads by id

- **WHEN** a note that has not been retracted is loaded by its id
- **THEN** it is returned whole

### Requirement: The list query and its count share one filter definition

The paged list and its total count SHALL be produced from a single specification, so the reported total can
never describe a differently-filtered set than the rows returned.

#### Scenario: The total matches the filter

- **WHEN** a filtered list is requested with a page size smaller than the number of matches
- **THEN** the reported total counts the matching notes, not every note
