## ADDED Requirements

### Requirement: Every owner reference is a real foreign key that restricts deletion

Each of the five owner references SHALL carry a genuine foreign key, and each SHALL restrict deletion of the row
it points at, so an owner cannot vanish out from under the documents filed against it.

Each SHALL be indexed, because a per-owner listing is the primary read this aggregate serves.

The exactly-one rule SHALL NOT be expressed as a database check constraint. "Exactly one of five columns is
non-null" has no column-level expression, and this module keeps its invariants in the domain rather than the
schema.

#### Scenario: A document round-trips

- **WHEN** a document is persisted and read back in a new context
- **THEN** its title, description, type, owner and file metadata are unchanged

#### Scenario: An owner cannot be deleted while documents reference it

- **WHEN** deletion is attempted on a partner that a document references
- **THEN** the database refuses it

#### Scenario: An unknown owner is refused by the database

- **WHEN** a document naming an owner identifier that exists in no table is saved
- **THEN** the database refuses it

### Requirement: The storage key is unique and every text column is bounded

The storage key SHALL carry a unique index. The key is generated server-side and collision is already
impossible by construction, so this exists to surface a key-generation defect at the database rather than as two
records quietly sharing one file.

Every text column SHALL be bounded: the storage key, the original file name, the content type, the title and the
description. The bounds SHALL come from constants on the aggregate, so the validator and the schema cannot
disagree.

The uploader SHALL be a required identifier carrying **no** foreign key — it names a user in another module — and
SHALL be a field of the aggregate rather than a reading of the audit column, because the document list filters by
it and a filter is a read that decides.

#### Scenario: Two documents cannot share a storage key

- **WHEN** a second document is saved carrying a storage key already in use
- **THEN** the database refuses it

#### Scenario: Audit columns are stamped centrally

- **WHEN** a document is created and later edited
- **THEN** its creation and modification timestamps and actors are recorded without the domain setting them

### Requirement: Concurrent metadata edits are detected rather than silently merged

Because the describing fields are editable, the row SHALL carry an optimistic-concurrency token, so two edits
racing on the same document surface as a conflict instead of one silently overwriting the other.

#### Scenario: A stale edit is refused

- **WHEN** two edits are made against the same document from state read at the same moment
- **THEN** the second is refused as a concurrency conflict rather than overwriting the first

### Requirement: The list query and its count share one filter definition

The paged list and its total count SHALL be produced from a single specification, so the reported total can never
describe a differently-filtered set than the rows returned.

#### Scenario: The total reflects the filter

- **WHEN** a filtered list is requested with a page size smaller than the number of matches
- **THEN** the reported total counts the matching documents, not every document
