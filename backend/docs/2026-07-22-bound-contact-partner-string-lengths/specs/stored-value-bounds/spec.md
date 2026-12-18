## ADDED Requirements

### Requirement: A value object is invalid when it cannot be stored

A value object that wraps a persisted string SHALL treat length as part of validity, alongside format.
Its construction SHALL declare a maximum length and SHALL refuse a longer value, so a caller can never
hold an instance the system is unable to store. A format-only check is not sufficient: a pattern that
places no bound on length admits values that are well-formed and unstorable at the same time.

The maximum SHALL be declared on the value object itself, and the persistence mapping SHALL read that
declaration rather than repeat the number.

#### Scenario: An over-length value is refused at construction

- **WHEN** a contactable value object is constructed from a well-formed value longer than its declared
  maximum
- **THEN** construction fails the same way a malformed value does, and no instance is produced

#### Scenario: A value at the maximum is accepted

- **WHEN** a value object is constructed from a well-formed value of exactly its declared maximum
  length
- **THEN** it is produced and can be persisted, so the declared maximum is usable rather than one
  character optimistic

#### Scenario: The mapping and the type agree by construction

- **WHEN** the column mapping for a bounded value object is read
- **THEN** its length comes from the type's declaration, so the two cannot be changed independently

### Requirement: Every persisted string on a write surface is bounded by validation

A create or update command SHALL reject a string longer than the column that stores it, and SHALL do so
as a validation error naming the field. A length overflow SHALL NOT reach the database, and SHALL NOT
be reported as a server fault.

This covers plain string columns as well as those behind a value object: an address line has no type
guarding it, so the write surface is the only thing standing between the request and the column.

#### Scenario: An over-length contact detail is a client error

- **WHEN** a contact is created or updated with an email, phone, WhatsApp number or emergency contact
  longer than its column allows
- **THEN** the response is a validation error naming that field, and no write is attempted

#### Scenario: An over-length partner detail is a client error

- **WHEN** a partner is created or updated with an email, phone, website, address line, city, state or
  postal code longer than its column allows
- **THEN** the response is a validation error naming that field, and no write is attempted

#### Scenario: Create and update refuse the same values

- **WHEN** the same over-length value is submitted to an aggregate's create surface and to its update
  surface
- **THEN** both reject it, so a value that cannot be created cannot be reached by editing either

#### Scenario: A length failure reads as a length failure

- **WHEN** a well-formed but over-length email address is submitted
- **THEN** the error says the value is too long rather than reporting it as malformed, because the
  submitter needs to know which of the two to correct

### Requirement: Validation of a shared value type has one entry point

Format and length rules for a shared value type SHALL live on the type, and validators SHALL reach them
through the type's non-throwing construction rather than restating the rule or catching an exception
from the throwing one. Helper code that duplicates a rule the type already owns SHALL NOT be kept when
nothing calls it.

#### Scenario: A validator does not restate the rule

- **WHEN** a command validator checks a contactable value
- **THEN** it calls the value type's non-throwing construction, so the rule has one home and cannot
  drift between layers

#### Scenario: An unused duplicate is removed rather than left in place

- **WHEN** helper code duplicates a value type's validation and has no call sites
- **THEN** it is deleted, because an uncalled second copy of a rule is a future contradiction rather
  than a convenience
