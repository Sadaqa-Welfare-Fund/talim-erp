## MODIFIED Requirements

### Requirement: Read notes

The system SHALL return a paged list of notes, requiring `srm:notes.read`, newest first. Each row SHALL carry the
note whole — its body, its author as `{ id, name }`, whichever owner reference is set as `{ id, name }`, and its
audit metadata.

There SHALL be no separate single-note read: a note is small enough that the list returns it complete, and a
second surface would only duplicate it.

The list SHALL accept optional filters: a free-text search over the body; author user ids; partner, campaign,
project, contact and **task** ids; and a written-date window. The response SHALL carry the page number, page
size, total count and total pages, and the total SHALL reflect the same filters as the page.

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

#### Scenario: Naming two owner kinds returns both

- **WHEN** the list is filtered by a partner id and a task id together
- **THEN** the notes owned by that partner and the notes written against that task are all returned

#### Scenario: Widening across kinds does not reach through the chain

- **WHEN** the list is filtered by a partner id and a project id, and a note is owned by a task belonging to that
  partner
- **THEN** that note is still not returned — the widening spans the kinds the caller named, and the note's owner
  is a task, which they did not

#### Scenario: A single owner kind is unchanged

- **WHEN** the list is filtered by one owner kind alone
- **THEN** the result is exactly what that filter returned before owner kinds widened across each other

#### Scenario: The author filter narrows the widened owner group

- **WHEN** the list is filtered by a partner id, a task id and an author id
- **THEN** only that author's notes are returned, drawn from those owned by either the partner or the task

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

#### Scenario: A one-day written window returns that whole day

- **WHEN** the list is filtered with the same date as both the start and the end of the written-date window
- **THEN** every note written at any hour of that day is returned, not only one written at the exact start of it

#### Scenario: The task filter widens across ids

- **WHEN** the list is filtered by two task ids
- **THEN** notes owned by either task are returned, and the result is not empty
