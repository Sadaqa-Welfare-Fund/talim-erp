## ADDED Requirements

### Requirement: A document is a titled file about exactly one thing

The system SHALL persist a document as an aggregate root carrying a title, an optional description, a document
type reference, exactly one owner reference, the stored file's metadata, and the id of the user who uploaded it.

The title SHALL be required and bounded. The description SHALL be optional and bounded — blank SHALL normalise to
absent, so an empty string and no description are the same thing. Every other SRM aggregate that carries free
prose treats it this way.

A document SHALL carry no expiry, no compliance status and no verification flag. Those describe a *judgement*
about a document rather than the document itself, and belong to the aggregate that makes the judgement.

#### Scenario: A document is created with its required core

- **WHEN** a document is created with a title, a type, an owner and its file metadata
- **THEN** it is complete, and its identifier is assigned

#### Scenario: A document cannot exist without a title

- **WHEN** a document is constructed with a blank title
- **THEN** the aggregate refuses it

#### Scenario: A blank description becomes absent

- **WHEN** a document is created with a description of only whitespace
- **THEN** it reads back with no description

### Requirement: A document has exactly one owner

A document SHALL reference exactly one of a partner, a campaign, a project, a contact or a task. Referencing none
SHALL be refused, and so SHALL referencing more than one. Both halves SHALL be enforced by the aggregate itself,
so neither can be bypassed by a caller that skips validation.

A document is filed *against* something. It is only ever read from its owner's detail screen, so one that names
nothing is uploaded and then reachable from nowhere. A task is an owner on the same terms as the other four:
because a task itself names exactly one of the four, naming a task transitively names a partner, a campaign, a
project or a contact.

An empty identifier SHALL NOT count as a reference. A payload carrying only empty identifiers names no owner.

#### Scenario: A document with a single owner is accepted

- **WHEN** a document is created referencing only a partner
- **THEN** it is persisted with that partner and the other four references absent

#### Scenario: A document with no owner is refused

- **WHEN** a document is constructed with none of the five owner references set
- **THEN** the aggregate refuses it

#### Scenario: A document with two owners is refused

- **WHEN** a document is constructed with both a project and a contact
- **THEN** the aggregate refuses it

#### Scenario: Empty identifiers alone are refused as no owner

- **WHEN** a document is constructed with every owner reference set to an empty identifier
- **THEN** the aggregate refuses it

### Requirement: The file is frozen at upload; only the describing fields change

The storage key, the original file name, the content type, the size and the owner SHALL be immutable once the
document exists. The title, the description and the document type SHALL be editable.

Replacing a document's bytes is not an operation. A new file is a new document — otherwise a record's history
would silently describe content it no longer holds, and every reference to it would change meaning without
changing.

The size SHALL record the bytes actually stored, and the content type SHALL be the one determined from those
bytes, never a value a client supplied.

#### Scenario: Metadata is replaced

- **WHEN** a document's title, description and type are updated
- **THEN** the new values are stored and the file metadata is unchanged

#### Scenario: There is no way to change the stored file

- **WHEN** the aggregate's public surface is inspected
- **THEN** no operation replaces the storage key, the content type, the size or the original file name

#### Scenario: The owner cannot be re-targeted

- **WHEN** an update is attempted against a document
- **THEN** the owner it was filed under is unchanged

### Requirement: Removal hides the document without destroying the record

Removing a document SHALL mark it deleted rather than deleting the row, and SHALL be excluded from every read
without each query having to ask.

The stored bytes SHALL be deleted, and SHALL be deleted only **after** the removal is durably committed. Deleting
them before the commit succeeds would leave a live row pointing at content that no longer exists if the commit
then failed.

Removal SHALL be idempotent at the aggregate: marking an already-removed document removed again SHALL leave the
original moment and actor untouched.

#### Scenario: The row survives removal

- **WHEN** a document is removed
- **THEN** its row is still present, marked deleted, carrying when and by whom

#### Scenario: A removed document leaves every read

- **WHEN** a query for documents is issued that says nothing about removal
- **THEN** removed documents are absent from its results

#### Scenario: The bytes go only after the commit

- **WHEN** a document is removed and the transaction commits
- **THEN** the stored file is deleted afterwards

#### Scenario: A failed commit leaves the bytes intact

- **WHEN** a document removal fails to commit
- **THEN** the stored file is still present and the document still reads normally
