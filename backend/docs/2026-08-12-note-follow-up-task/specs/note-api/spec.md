# note-api Specification (delta)

## MODIFIED Requirements

### Requirement: Write a note

The system SHALL allow an authorized user to write a note, requiring `srm:notes.manage`. The request SHALL carry
a body and **exactly one** owner reference — a partner, a campaign, a project, a contact or a **task**.

The author SHALL be taken from the authenticated request, never from the payload. A note SHALL be attributed to
the user making the call and to no one else; the write surface SHALL offer no way to name a different author. A
caller who cannot be resolved to a local user SHALL be rejected with a validation error naming the author rather
than having a note written under no one.

The body SHALL be required and bounded. The author SHALL be verified to name an **active** user, and the owner
id supplied SHALL be verified to exist; an unknown reference SHALL be reported as a validation error naming the
offending field. A note referencing no owner SHALL be rejected with a validation error, and so SHALL a note
referencing more than one.

A task SHALL be an owner on the same terms as the other four, not in addition to them: a note naming a task
SHALL NOT also name that task's partner, campaign, project or contact. The task already carries its own owner
references, so the note storing them again could only produce two records that disagree.

The request SHALL additionally accept an **incident flag**, defaulting to false when absent, recording that the
note describes something that went wrong. It changes no other behaviour of the write: it is stored, returned,
and gates nothing.

The request SHALL additionally accept an optional **follow-up block**. When present it SHALL be a single nested
object rather than a set of independently optional fields, so that "a follow-up is being requested" is one
question with one answer — a payload naming three of its fields and omitting two describes a request the system
does not accept, and SHALL NOT be expressible as a valid shape. When present, the note SHALL be recorded as
having required a follow-up, and a task SHALL be created per `note-follow-up-task`.

#### Scenario: Writing a note marked as an incident

- **WHEN** an authorized user submits a body, an owner id and the incident flag
- **THEN** the system persists the note recorded as an incident, and returns it with that flag set

#### Scenario: The incident flag defaults to false

- **WHEN** an authorized user submits a body and an owner id without naming the incident flag
- **THEN** the note is persisted as not an incident

#### Scenario: Writing a note with a follow-up

- **WHEN** an authorized user submits a body, an owner id and a complete follow-up block
- **THEN** the system persists the note recorded as having required a follow-up, creates the task, and returns
  the note with its follow-up named

#### Scenario: A partial follow-up block is rejected

- **WHEN** an authorized user submits a follow-up block naming a title and a due date but no task type
- **THEN** the system rejects the request with a validation error naming the missing field, and writes nothing

### Requirement: Read notes

The system SHALL return a paged list of notes, requiring `srm:notes.read`, newest first. Each row SHALL carry the
note whole — its body, its author as `{ id, name }`, whichever owner reference is set as `{ id, name }`, **its
incident flag, whether a follow-up was required, and its follow-up task when one exists**, and its audit
metadata.

The follow-up SHALL be reported as `{ id, title, status }` — a reference a reader can act on, not a bare
identifier. It SHALL be resolved for the **whole page in one lookup**, alongside the reference names the list
already resolves, and SHALL be looked up not at all when no note in the page required a follow-up.

The follow-up SHALL be absent while the note still reports that one was required, whenever no task names that
note as its source. The two fields SHALL NOT be treated as redundant: the flag is what the note recorded at the
time and the reference is what exists now, and `note-follow-up-task` states why the first outlives the second.

There SHALL be no separate single-note read: a note is small enough that the list returns it complete, and a
second surface would only duplicate it.

The list SHALL accept optional filters: a free-text search over the body; author user ids; partner, campaign,
project, contact and **task** ids; and a written-date window. The response SHALL carry the page number, page
size, total count and total pages, and the total SHALL reflect the same filters as the page.

The list SHALL NOT filter on the incident flag or on the follow-up. Both are returned so a client can render
them; neither narrows the query, and adding either is a later decision rather than an omission here.

The written-date window SHALL take calendar dates and cover whole UTC days, per `list-date-windows`: a window
naming a single day returns every note written at any hour of it. The ordering — newest first — SHALL end on
the note's identifier, per `paged-query-ordering`, because two notes written in the same instant would
otherwise have no defined relative order across pages.

Every owner filter SHALL widen across the ids supplied — notes whose owner is **any** of them — because a note
has exactly one owner, so a conjunction would be unsatisfiable and would empty every multi-value page.

The owner filters SHALL widen **across kinds** on the same reasoning, not only within one. The sentence above is
about the ids inside a single filter; the same argument runs one level up, because the five owner columns are
one owner expressed five ways. Requiring a partner id **and** a task id asks for a note with two owners, which
no note can have, so naming more than one owner kind SHALL return the notes matching **any** of the kinds named
rather than an empty page. The widening SHALL cover only the owner filters that carry ids.

The author filter and the written-date window SHALL continue to narrow, restricting the owner group as a whole
rather than joining it: a note really can be written by a given author about a given partner, so a conjunction
there is satisfiable and meaningful.

A note owned by a task SHALL be reachable by filtering on that task. It SHALL NOT be returned by a filter on
the task's own partner, campaign, project or contact: the note names the task, and nothing else. Widening across
the kinds a caller **named** SHALL NOT be read as reaching into owners they did not name.

#### Scenario: A note with a follow-up carries its task

- **WHEN** an authorized user lists notes and one of them caused a follow-up task
- **THEN** that row carries the task's id, title and status

#### Scenario: A note whose follow-up task is gone

- **WHEN** an authorized user lists notes and one of them recorded a required follow-up that no task names
- **THEN** that row reports the follow-up as required and carries no follow-up task

#### Scenario: A page with no follow-ups costs no extra query

- **WHEN** an authorized user lists a page of notes, none of which required a follow-up
- **THEN** the follow-up lookup is not issued

#### Scenario: The incident flag is returned but does not filter

- **WHEN** an authorized user lists notes
- **THEN** each row carries its incident flag, and no request parameter narrows the list by it
