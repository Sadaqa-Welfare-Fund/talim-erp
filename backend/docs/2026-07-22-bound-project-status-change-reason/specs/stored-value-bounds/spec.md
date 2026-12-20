## MODIFIED Requirements

### Requirement: Every persisted string on a write surface is bounded by validation

A create or update command SHALL reject a string longer than the column that stores it, and SHALL do so
as a validation error naming the field. A length overflow SHALL NOT reach the database, and SHALL NOT
be reported as a server fault.

This covers plain string columns as well as those behind a value object: an address line has no type
guarding it, so the write surface is the only thing standing between the request and the column. It
covers every command that writes a string, not only create and update — a transition command that
records why the transition happened is writing to a column like any other.

Where one command field reaches more than one column, the bound SHALL hold on every path that field can
take, and SHALL NOT be conditioned on a branch that only some of those paths satisfy.

#### Scenario: An over-length contact detail is a client error

- **WHEN** a contact is created or updated with an email, phone, WhatsApp number or emergency contact
  longer than its column allows
- **THEN** the response is a validation error naming that field, and no write is attempted

#### Scenario: An over-length partner detail is a client error

- **WHEN** a partner is created or updated with an email, phone, website, address line, city, state or
  postal code longer than its column allows
- **THEN** the response is a validation error naming that field, and no write is attempted

#### Scenario: An over-length transition reason is a client error

- **WHEN** a project is rejected, cancelled or paused with a reason longer than its column allows
- **THEN** the response is a validation error naming the reason, and the transition does not happen

#### Scenario: A reason is bounded on every path it can reach

- **WHEN** one command field is stored in different columns depending on the transition requested —
  a reason becoming a rejection reason or a cancellation reason
- **THEN** the bound applies whichever path is taken, including a path where supplying the value is
  optional, so the check does not depend on a branch that only some callers reach

#### Scenario: Create and update refuse the same values

- **WHEN** the same over-length value is submitted to an aggregate's create surface and to its update
  surface
- **THEN** both reject it, so a value that cannot be created cannot be reached by editing either

#### Scenario: A length failure reads as a length failure

- **WHEN** a well-formed but over-length email address is submitted
- **THEN** the error says the value is too long rather than reporting it as malformed, because the
  submitter needs to know which of the two to correct
