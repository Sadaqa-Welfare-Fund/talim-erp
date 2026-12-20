## ADDED Requirements

### Requirement: A contact round-trips whole

A Contact SHALL persist to a `Contacts` table and read back carrying every value it was saved with: its name,
job title, city, country reference, channels, preferred channel, type, status, partner link, languages,
additional emails and additional phones.

Value objects SHALL persist as their underlying value and rebuild through their factory on read. SmartEnums
SHALL persist **by name**, not by ordinal, so a reordered enum cannot silently reinterpret stored rows.

#### Scenario: Aggregate survives a round-trip

- **WHEN** a contact carrying every optional attribute is saved and read back in a fresh context
- **THEN** every value matches what was saved

#### Scenario: SmartEnums stored by name

- **WHEN** a contact's status, type and preferred channel are persisted
- **THEN** the stored columns carry the member names, and reading rebuilds the same members

#### Scenario: Email and phone rebuild through their factories

- **WHEN** a contact with an email, phone, WhatsApp number and emergency contact is read back
- **THEN** each is a value object equal to the one saved

### Requirement: The country and partner references are foreign keys

A contact's country SHALL be a required scalar column with a foreign key to the Countries catalogue, restricted
on delete: a country in use cannot be removed out from under a contact.

A contact's partner link SHALL be an optional scalar column with a foreign key to `Partners`, set to null on
delete: deleting a partner orphans its contacts rather than deleting them.

`Partner.PrimaryContactId` SHALL remain without a foreign key. A key in both directions would close a reference
cycle between the two tables, and the link is deliberately unchanged.

#### Scenario: Unknown country id rejected by the database

- **WHEN** a contact is written with a country id that no catalogue row matches
- **THEN** the write fails on the foreign key rather than storing a dangling reference

#### Scenario: Deleting a partner orphans its contacts

- **WHEN** a partner referenced by a contact is deleted
- **THEN** the contact survives with its partner link cleared

#### Scenario: A referenced country cannot be deleted

- **WHEN** a country referenced by a contact is deleted
- **THEN** the delete is refused

### Requirement: Languages persist as link rows in a join table

A contact's languages SHALL persist as one row per reference in a `ContactLanguages` join table, keyed by
contact id and language id so a language is referenced at most once per contact. Each row SHALL carry a foreign
key to the Languages catalogue, restricted on delete.

The link rows SHALL be deleted when their contact is deleted: they are part of the aggregate, not independent
records.

#### Scenario: One row per language reference

- **WHEN** a contact referencing three languages is saved
- **THEN** the join table carries three rows for that contact

#### Scenario: Unknown language id rejected by the database

- **WHEN** a link row is written with a language id that no catalogue row matches
- **THEN** the write fails on the foreign key

#### Scenario: A referenced language cannot be deleted

- **WHEN** a language referenced by a contact is deleted
- **THEN** the delete is refused

#### Scenario: Deleting a contact removes its link rows

- **WHEN** a contact referencing languages is deleted
- **THEN** its join-table rows are deleted with it

### Requirement: The language collection is mapped through its navigation

The language collection SHALL be mapped through the aggregate's read-only `Languages` navigation, with the
backing field named as the write access mode — not mapped by the backing field's name.

Both spellings produce the same table, the same keys and the same cascade, and only one of them lets the
database provider translate a predicate over the collection. The filters depend on the difference, and nothing
in the compiler reports it: a collection mapped the wrong way yields a filter that silently mis-translates or
evaluates in memory.

The id projection SHALL be ignored by the mapping. It is computed in memory and is not a column.

#### Scenario: A filter over languages translates to SQL

- **WHEN** contacts are queried with a filter over their language references
- **THEN** the predicate is evaluated by the database, not in memory, and returns the correct rows

#### Scenario: The id projection is not a column

- **WHEN** the model is built
- **THEN** the language id projection maps to no column and no shadow property

#### Scenario: Writes go through the backing field

- **WHEN** a contact's languages are replaced through the aggregate's setter
- **THEN** the change persists, the navigation being read-only and the backing field being the write surface

### Requirement: Additional emails and phones are stored as serialized documents

A contact's additional emails and additional phones SHALL each persist as a single serialized document column
defaulting to an empty collection, following the pattern already used for a partner's bank accounts, with a
value comparer so change tracking sees edits to the collection.

They SHALL NOT be filterable: they are secondary details no requirement queries. The public accessors SHALL be
ignored by the mapping.

#### Scenario: Collections round-trip through serialization

- **WHEN** a contact with additional emails and phones is saved and read back
- **THEN** both collections match what was saved, in order

#### Scenario: A contact with no additional channels

- **WHEN** a contact is saved having supplied neither collection
- **THEN** both read back empty rather than null

#### Scenario: Replacing a collection is detected

- **WHEN** a contact's additional emails are replaced and saved
- **THEN** the new collection is persisted

### Requirement: A contact is loaded with its references before a full-replace write

The repository SHALL expose a method that loads a contact together with its language references, and SHALL NOT
override the inherited load-by-id to do it. The dependency stays visible at the call site: a handler that reads
or replaces references calls the explicit method, and it is obvious which do.

Loading by primary key alone resolves to a lookup that never loads a navigation. A contact so loaded presents an
empty language set, and a full-replace setter clears against that emptiness — erasing every language the contact
had, with no error anywhere. A response's empty reference set SHALL mean the contact references nothing, never
that nothing was loaded.

Every handler returning a full contact SHALL use the explicit load, including those whose own mutation touches
no reference: they still return the whole contact and must return it truthfully.

#### Scenario: The explicit load carries languages

- **WHEN** a contact referencing languages is loaded through the repository's reference-loading method
- **THEN** the loaded contact carries those language ids

#### Scenario: An update that touches no languages does not erase them

- **WHEN** a contact referencing languages is loaded and updated with a change to its job title only
- **THEN** the contact still references the same languages after the write

#### Scenario: Replacing languages against stored state

- **WHEN** a contact referencing two languages is loaded and updated with one of them plus a new one
- **THEN** the join table ends with exactly those two rows, the dropped one removed and no duplicate key error
