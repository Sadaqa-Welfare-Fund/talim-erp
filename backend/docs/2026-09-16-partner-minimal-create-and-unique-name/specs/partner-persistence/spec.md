## ADDED Requirements

### Requirement: The partner contact columns are optional

The `Partners` table SHALL store `Phone`, `AddressLine1`, `AddressCityId` and `AddressCountryId` as nullable, so
that a partner can be persisted from its core alone. `AddressLine2`, `AddressState` and `AddressPostalCode` were
already nullable and are unchanged.

The owned `Address` SHALL be optional as a whole: when a partner carries no address, an insert SHALL write NULL
into every address column rather than a default. `AddressLine1` and `AddressCountryId` remain required *within* a
present address, and that requirement is enforced by `Address.Create`, not by the column.

#### Scenario: A partner with no address is persisted

- **WHEN** a partner with no phone and no address is written
- **THEN** the row is stored with NULL in every contact and address column

#### Scenario: A present address still carries its anchor

- **WHEN** an address is supplied
- **THEN** the row carries a line 1 and a country, and the city may be NULL

### Requirement: The address foreign keys carry no default

`Partners.AddressCityId` SHALL NOT have a database default, and neither SHALL `Partners.AddressCountryId`. The
city column acquired a default of the empty Guid when it was added as a NOT NULL column to a table that already
had rows, and `ALTER COLUMN ... DROP NOT NULL` does not remove it. A default on a foreign key is a value that
cannot satisfy the constraint: an insert omitting the column receives the empty Guid and fails with a foreign
key violation instead of storing NULL.

#### Scenario: An insert that omits the city column succeeds

- **WHEN** a partner is inserted with no address at all
- **THEN** the insert succeeds and no foreign key violation is raised

### Requirement: The partner name is uniquely indexed

`Partners` SHALL carry a stored computed column `NormalizedName` holding `lower("Name")`, with a unique index
over it named `IX_Partners_NormalizedName`. The plain index `IX_Partners_Name` SHALL be retained: unlike the
catalogue configurations, whose name index was unique and therefore duplicated the new one, this index is not and
it carries the partners list's ordering.

#### Scenario: A case-variant duplicate is rejected by the database

- **WHEN** a second partner is written with a name differing from an existing one only by letter case
- **THEN** the write fails with a unique-constraint violation

#### Scenario: Names differing beyond case are both stored

- **WHEN** two partners are written with names that are not case variants of one another
- **THEN** both rows are stored
