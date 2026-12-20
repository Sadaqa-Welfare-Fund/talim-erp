## ADDED Requirements

### Requirement: A catalogue name has one declared length, and validation refuses what storage cannot hold

The system SHALL declare each catalogue's maximum name length once, on the aggregate that owns the
name, and both the persistence mapping and the command validators SHALL read that declaration rather
than repeat the number. A value that storage cannot hold SHALL be refused as a client error before it
reaches the database, so a length overflow is never reported as a server fault.

Catalogues MAY differ from each other in length — a currency name is not a program-area name — and
this requirement does not impose a single value across the catalogue family. What it forbids is one
catalogue disagreeing with itself across layers.

#### Scenario: A name longer than the column is rejected as a client error

- **WHEN** a create or update names a catalogue row with more characters than that catalogue's
  declared maximum
- **THEN** the response is a validation error naming the field, and no write is attempted

#### Scenario: A name at the limit is accepted

- **WHEN** a create or update supplies a name of exactly the declared maximum length
- **THEN** the row is written, so the declared length is genuinely usable rather than one character
  optimistic

#### Scenario: Create and update agree on the limit

- **WHEN** the same name is submitted to a catalogue's create route and to its update route
- **THEN** both accept it or both reject it — a name that can be created can also be set by an update

#### Scenario: Changing the length is a single edit

- **WHEN** a catalogue's maximum name length is changed
- **THEN** the column mapping and the validators follow from the one declaration, so no layer can be
  left behind holding the previous value

### Requirement: A catalogue's user-facing text names the catalogue it belongs to

Validation messages, aggregate documentation and request contracts SHALL name the catalogue they
describe. Reference-data catalogues are written from a shared shape, and text carried over from a
sibling — a country validator reporting a campaign-type error — misdirects the reader at the moment
they are trying to correct their input.

#### Scenario: A rejected country reports a country error

- **WHEN** a create or update supplies a country with a missing or invalid name or code
- **THEN** the message names the country field, and no other catalogue is mentioned

#### Scenario: Every catalogue's messages name itself

- **WHEN** any catalogue's validation messages are read
- **THEN** each names its own catalogue, so no message identifies a sibling catalogue instead
