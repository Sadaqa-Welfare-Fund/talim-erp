## MODIFIED Requirements

### Requirement: Contact columns

`ContactType`, `PreferredChannel`, `CountryId` and `CityId` SHALL be nullable. A row holding a city without a
country SHALL NOT be produced by the domain, which refuses that pairing.

A revert of the nullability migrations SHALL backfill the two enum columns with parseable member names —
`Other` for contact type, `Email` for preferred channel. An empty string parses as neither and would throw on
the next read.

#### Scenario: A contact stored with only its required fields

- **WHEN** a contact is created with only a name, email and phone
- **THEN** its contact type, preferred channel, country and city columns are null

### Requirement: Contact statistics partition every axis

Each axis that can hold an absent value SHALL carry an `Unspecified` bucket. Closed axes SHALL place it last
and SHALL include it whether or not it is zero. The open country axis SHALL place it first and SHALL omit it at
zero.

#### Scenario: Contacts with no contact type

- **WHEN** statistics are read for a set of contacts, some with no contact type
- **THEN** the contact-type axis carries an `Unspecified` bucket, last, counting them
