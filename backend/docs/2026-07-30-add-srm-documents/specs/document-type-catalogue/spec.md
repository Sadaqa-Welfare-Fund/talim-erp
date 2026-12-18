## ADDED Requirements

### Requirement: Document types are editable reference data

The system SHALL persist a document type as an aggregate root carrying a name, an optional description and an
active flag.

The name SHALL be unique case-insensitively and bounded. The description SHALL be optional and bounded — it is
guidance for whoever curates the list ("the signed agreement, not the draft"), which is why this catalogue
carries one where most do not.

A retired type SHALL be deactivated rather than deleted, so documents already filed under it keep reading
correctly.

The type SHALL be a label and nothing more. Nothing in the system SHALL read a document's type and decide
behaviour from it — not which files are acceptable, not how large they may be, not whether they expire. Those
rules, when they arrive, belong to the code that enforces them or to the aggregate that makes the judgement.

#### Scenario: A type is created

- **WHEN** an authorized user creates a document type with a name
- **THEN** it is persisted, active, and returned with its generated id

#### Scenario: A duplicate name is refused regardless of casing

- **WHEN** an authorized user creates a type whose name differs from an existing one only by casing
- **THEN** the system refuses it

#### Scenario: A retired type keeps its documents readable

- **WHEN** a type is deactivated
- **THEN** documents already filed under it still read back naming it

#### Scenario: A blank name is refused

- **WHEN** an authorized user submits a type with a blank name
- **THEN** the system rejects the request

### Requirement: The document type catalogue is managed through the shared catalogue surface

The system SHALL expose create, list, get and update for document types, on the same route shape, permission
model and paging behaviour as every other SRM catalogue.

The list SHALL be filterable by active state, so an editor can offer only current types while a reader can still
resolve a retired one.

#### Scenario: Listing only active types

- **WHEN** an authorized user lists document types filtered to active
- **THEN** deactivated types are absent

#### Scenario: A type is renamed

- **WHEN** an authorized user updates a type's name and description
- **THEN** the new values are persisted and documents referencing it resolve to the new name
