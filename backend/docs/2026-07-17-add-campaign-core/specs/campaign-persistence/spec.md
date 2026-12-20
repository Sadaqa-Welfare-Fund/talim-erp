## ADDED Requirements

### Requirement: The campaign is stored in one table

The system SHALL persist a campaign as a single row in a `Campaigns` table, carrying its name, optional
description, type reference, period, status, and optional manager. A campaign holds no child collections, so no
join table exists and no reference is eager-loaded beyond the row itself.

#### Scenario: A campaign round-trips whole

- **WHEN** a campaign is persisted and read back by id
- **THEN** every field it was stored with — name, description, type, period, status, manager — comes back equal

### Requirement: The type is a required scalar foreign key

A campaign SHALL reference its type by id as a scalar foreign key to the CampaignTypes catalogue, with restricted
delete. A campaign has exactly one type, so this is a scalar column with a foreign key, not a join table. The
campaign SHALL NOT navigate into the CampaignType aggregate.

#### Scenario: An unknown type id cannot be stored

- **WHEN** a campaign row is written with a type id matching no CampaignTypes row
- **THEN** the foreign key rejects the write

#### Scenario: The type column is indexed

- **WHEN** the schema is generated
- **THEN** the campaign type foreign-key column carries an index, so a filter by type is an index seek

### Requirement: The period is two indexed date columns, not a document

The campaign's period SHALL be stored as two scalar columns, `StartDate` and `EndDate`, both required and both
indexed for date-range querying. It SHALL NOT be stored as a JSON document: the list filters campaigns by date,
which a document column cannot serve as an index seek.

Both dates SHALL be persisted as UTC, consistently with every other timestamp in the module.

#### Scenario: The period is queryable by date

- **WHEN** campaigns are filtered by a date window
- **THEN** the predicate reads the `StartDate` and `EndDate` columns directly, without deserializing a document

#### Scenario: The start column is indexed

- **WHEN** the schema is generated
- **THEN** the `StartDate` column carries an index

### Requirement: The status persists by name

The campaign's status SHALL be stored as its `SmartEnum` name, never its ordinal, so that reordering the enum in
code cannot reinterpret stored rows. The status column SHALL be indexed, a list filter reading it directly.

#### Scenario: A reordered enum does not reinterpret stored rows

- **WHEN** a campaign stored as `Completed` is read after the enum's declaration order changes
- **THEN** it reads back as `Completed`, the value having been stored by name

### Requirement: The manager is a bare optional id

The campaign's manager SHALL be stored as an optional `Guid` with no foreign key and no referential constraint.
The Identity module does not exist yet, so there is no user table to point at; the column holds whatever id the
caller supplied, unvalidated.

#### Scenario: A campaign persists without a manager

- **WHEN** a campaign is stored with no manager id
- **THEN** the row persists with a null manager and reads back with none
