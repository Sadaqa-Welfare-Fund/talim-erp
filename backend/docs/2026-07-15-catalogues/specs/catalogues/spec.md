## ADDED Requirements

### Requirement: A catalogue is a database aggregate; domain logic stays a SmartEnum

A controlled vocabulary that carries **no domain logic** SHALL be a database-backed catalogue aggregate: an
editable row, referenced by `Guid`. A closed set that carries **domain logic** — a state machine, an ordered
scale, or a discriminator the domain branches on — SHALL remain a `SmartEnum` compiled into the binary.

The test SHALL be behavioural, not structural: *does anything read this value and decide?* Being a short, flat
list is not sufficient reason to put a set in the database, and being editable-in-principle is not sufficient
reason to take one out of the code.

Today: `Country`, `Language`, `ProgramArea`, `PartnerType` and `RedFlag` are database catalogues. `PartnerStatus`
(guarded transitions), `DueDiligenceStatus` (a process state), `RiskLevel` (an ordered scale) and
`ProgramAreaRole` (discriminates two kinds of link row) are `SmartEnum`s.

#### Scenario: A label is added without a deployment

- **WHEN** an administrator adds a new country, language, program area, partner type or red flag
- **THEN** it is immediately available to reference, with no code change and no release

#### Scenario: A lifecycle value is not editable at runtime

- **WHEN** the partner statuses, due-diligence statuses or risk levels are read
- **THEN** they come from code, not from a table — they carry rules the code depends on

#### Scenario: Classification follows behaviour, not shape

- **WHEN** a closed set is a flat list of labels that nothing branches on
- **THEN** it belongs in the database, even if it resembles the enums that stay in code

### Requirement: A partner references catalogues by id, never by value

A Partner SHALL reference every catalogue by id, backed by a foreign key, so a referenced row is guaranteed to
exist. Catalogue values SHALL NOT be embedded in the partner, and SHALL NOT be stored as codes in a document
column.

A many-valued reference SHALL be stored in a join table. A single-valued reference SHALL be a scalar foreign-key
column. The Partner SHALL NOT navigate into the catalogue aggregates: each catalogue is its own aggregate root,
reached through its own bespoke repository.

Today: `PartnerCountries`, `PartnerLanguages`, `PartnerProgramAreas` and `PartnerRedFlags` are join tables;
`Partners.PartnerTypeId` is a scalar FK.

#### Scenario: An unknown reference cannot be stored

- **WHEN** a write references a catalogue id that does not exist
- **THEN** the system rejects it — referential integrity is enforced by the database, not only by validation

#### Scenario: Renaming a catalogue row does not touch its references

- **WHEN** a catalogue row is renamed
- **THEN** every partner referencing it still references it, and reads back the new name

#### Scenario: A reference is queryable

- **WHEN** partners are queried by a catalogue reference
- **THEN** the query resolves through the index on the reference, not by matching text inside a document

### Requirement: The catalogue directory returns id and name, and the id is the reference

`GET /api/srm/catalogues` SHALL return every catalogue in one response, each item as `{ id, name }`, where `id`
is the exact value the write endpoints accept.

Database catalogues SHALL expose the row's `Guid`. `SmartEnum` catalogues SHALL expose the code. Both SHALL
appear in the same envelope, and the shape of the `id` SHALL be what distinguishes them — a client SHALL NOT
need to know which kind a catalogue is in order to reference it.

An empty catalogue SHALL return its key with an empty list; the key SHALL NOT be missing. Inactive rows SHALL be
excluded from the directory but SHALL stay readable on partners that already reference them.

#### Scenario: The directory carries the value the write endpoints need

- **WHEN** a client reads the directory and sends an `id` back on a partner write
- **THEN** the write accepts it — no translation, no second lookup

#### Scenario: Both kinds of catalogue arrive together

- **WHEN** the directory is read
- **THEN** database catalogues carry `Guid` ids, `SmartEnum` catalogues carry codes, and both are in the same response

#### Scenario: Deactivating retires a value without rewriting history

- **WHEN** a catalogue row is deactivated
- **THEN** it disappears from the directory, and partners already referencing it keep and read the reference

### Requirement: Program-area references carry two different statements

A partner's program-area references SHALL be two independent sets, not one:

- **Served** (`Serves`) — what the partner claims it does. Part of its profile.
- **Judged** (`RecommendedFor`, `CautionFor`, `AvoidFor`) — the organisation's assessment of it. Part of
  compliance.

Replacing either set SHALL leave the other whole. A judgement SHALL NOT claim `Serves`. Judgements are a set,
not a verdict: the same area MAY carry contradictory judgements, and the system SHALL NOT police them.

A partner saying it delivers an area is not the same statement as the organisation trusting it there, and the
system SHALL NOT present them as one.

#### Scenario: The two sets survive each other

- **WHEN** a partner's served areas are replaced
- **THEN** its judgements are untouched, and vice versa

#### Scenario: A judgement cannot claim Serves

- **WHEN** a judgement is supplied with the role `Serves`
- **THEN** the system rejects it with a validation error

#### Scenario: Contradictory judgements are accepted

- **WHEN** the same area is judged both `RecommendedFor` and `CautionFor`
- **THEN** both persist

### Requirement: The partner list filters by catalogue reference, and the semantics are not uniform

`GET /api/partners` SHALL filter by catalogue reference. Within a filter over a **many-valued** reference,
supplied ids SHALL be ANDed: adding an id SHALL only narrow the result.

The **partner type** filter SHALL match membership instead. This SHALL NOT be treated as an inconsistency: a
partner has exactly one type, so requiring it to be two at once is unsatisfiable and would return an empty page
for every multi-value request. Membership is the only multi-value semantic a single-valued reference has.

Program areas SHALL be **two** filters — served and judged — matching the two statements above. There SHALL NOT
be a single role-blind program-area filter.

An unknown catalogue id SHALL match nothing rather than raise an error: filters are not validated against the
catalogues.

#### Scenario: Two ids over a many-valued reference mean both

- **WHEN** the list is filtered by two country ids
- **THEN** only partners referencing both are returned

#### Scenario: Two partner type ids mean either

- **WHEN** the list is filtered by two partner type ids
- **THEN** partners of either type are returned

#### Scenario: The served and judged filters are disjoint

- **WHEN** the list is filtered by a served program area
- **THEN** a partner that only carries a judgement for that area is excluded

#### Scenario: An unknown id is not an error

- **WHEN** the list is filtered by a catalogue id that exists nowhere
- **THEN** the result is empty and the request succeeds

### Requirement: The aggregate exposes its link rows read-only, and nothing more

The Partner aggregate SHALL expose its catalogue link rows as read-only collections, so a query can build a
predicate over them without the Domain naming any persistence type.

These accessors SHALL expose the **rows** — each carrying its discriminator where it has one — and SHALL NOT
present two kinds of statement as one merged concept. Mutation SHALL remain impossible through them: the write
surface is the aggregate's focused setters, each owning its own slice.

A computed accessor that projects in memory SHALL NOT be relied on for querying: it cannot be part of a
database predicate, and a filter built on one fails at runtime rather than falling back.

#### Scenario: A catalogue filter resolves in the database

- **WHEN** partners are filtered by a catalogue reference
- **THEN** the filter is evaluated by the database, never by loading partners and filtering in memory

#### Scenario: The links cannot be mutated through the navigation

- **WHEN** a caller holds a partner's link collection
- **THEN** it cannot add, remove or reorder rows — those go through the aggregate's setters

#### Scenario: The rows are not presented as a merged view

- **WHEN** a caller reads the program-area links
- **THEN** every row carries its role, and the two species remain distinguishable
