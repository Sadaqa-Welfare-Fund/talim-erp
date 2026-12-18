## MODIFIED Requirements

### Requirement: A contact round-trips whole

A Contact SHALL persist to a `Contacts` table and read back carrying every value it was saved with: its name,
job title, city, country reference, channels, preferred channel, type, activeness, partner link, languages,
additional emails and additional phones.

Value objects SHALL persist as their underlying value and rebuild through their factory on read. SmartEnums
SHALL persist **by name**, not by ordinal, so a reordered enum cannot silently reinterpret stored rows.
Activeness SHALL persist as a non-nullable `IsActive` boolean column with a supporting index, not as a
name-mapped SmartEnum: it is a two-state flag, not a closed set.

#### Scenario: Aggregate survives a round-trip

- **WHEN** a contact carrying every optional attribute is saved and read back in a fresh context
- **THEN** every value matches what was saved

#### Scenario: SmartEnums stored by name

- **WHEN** a contact's type and preferred channel are persisted
- **THEN** the stored columns carry the member names, and reading rebuilds the same members

#### Scenario: Activeness stored as a boolean

- **WHEN** a contact's activeness is persisted
- **THEN** the stored `IsActive` column is a boolean, and reading rebuilds the same flag

#### Scenario: Email and phone rebuild through their factories

- **WHEN** a contact with an email, phone, WhatsApp number and emergency contact is read back
- **THEN** each is a value object equal to the one saved

## ADDED Requirements

### Requirement: The status column migrates to an activeness boolean

The existing `Status` text column SHALL be replaced by an `IsActive` boolean column. The migration SHALL convert
stored rows so that a `Active` status becomes `IsActive = true` and any other status (`Inactive`, `Suspended`)
becomes `IsActive = false`, and SHALL move the index from the old column to the new one.

#### Scenario: Active rows migrate to true

- **WHEN** the migration runs over a contact stored with status `Active`
- **THEN** that contact reads back with `IsActive = true`

#### Scenario: Inactive and suspended rows migrate to false

- **WHEN** the migration runs over contacts stored with status `Inactive` or `Suspended`
- **THEN** both read back with `IsActive = false`
