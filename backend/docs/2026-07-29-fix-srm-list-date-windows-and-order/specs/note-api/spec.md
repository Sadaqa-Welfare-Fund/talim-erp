## MODIFIED Requirements

### Requirement: Read notes

The system SHALL return a paged list of notes, requiring `srm:notes.read`, newest first. Each row SHALL carry the
note whole — its body, its author as `{ id, name }`, whichever owner reference is set as `{ id, name }`, and its
audit metadata.

There SHALL be no separate single-note read: a note is small enough that the list returns it complete, and a
second surface would only duplicate it.

The list SHALL accept optional filters: a free-text search over the body; author user ids; partner, campaign,
project and contact ids; and a written-date window. The response SHALL carry the page number, page size, total
count and total pages, and the total SHALL reflect the same filters as the page.

The written-date window SHALL take calendar dates and cover whole UTC days, per `list-date-windows`: a window
naming a single day returns every note written at any hour of it. The ordering — newest first — SHALL end on
the note's identifier, per `paged-query-ordering`, because two notes written in the same instant would
otherwise have no defined relative order across pages.

#### Scenario: Reading a partner's notes

- **WHEN** an authorized user lists notes filtered to a partner
- **THEN** the system returns that partner's notes, newest first, each carrying its body and its named references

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
