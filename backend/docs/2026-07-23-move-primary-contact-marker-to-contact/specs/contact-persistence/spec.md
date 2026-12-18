## MODIFIED Requirements

### Requirement: The country and partner references are foreign keys

A contact's country SHALL be a required scalar column with a foreign key to the Countries catalogue, restricted
on delete: a country in use cannot be removed out from under a contact.

A contact's partner link SHALL be an optional scalar column with a foreign key to `Partners`, set to null on
delete: deleting a partner orphans its contacts rather than deleting them.

A contact's primary marker SHALL be a second optional scalar column with its own foreign key to `Partners`,
naming the partner the contact is primary for. Both keys point from `Contacts` to `Partners`, so no reference
cycle is closed and neither table has to be insertable first — which is what a pointer in the other direction
would have cost.

The marker SHALL be tied to the link by a database rule: it is either null, or equal to the contact's partner.
This is what makes a primary contact who is not a contact of that partner impossible to store, rather than merely
discouraged.

The rule SHALL be evaluated at commit rather than per statement. A partner's deletion sets the contact's partner
and its marker to null through two separate referential actions whose order is not defined; a rule read between
them would see a row that is momentarily inconsistent and refuse a delete that is legitimate. Deferring is what
makes the rule describe the state a transaction leaves behind rather than the states it passes through.

The marker SHALL be unique. Nulls do not collide, so unmarked and unlinked contacts are unconstrained, and the
uniqueness costs nothing on the rows that do not use it. It SHALL also be evaluated at commit, so that moving the
marker from one contact to another within a single transaction is legal regardless of the order the two writes
reach the database.

`Partners` SHALL NOT carry a column pointing at its primary contact.

#### Scenario: Unknown country id rejected by the database

- **WHEN** a contact is written with a country id that no catalogue row matches
- **THEN** the write fails on the foreign key rather than storing a dangling reference

#### Scenario: Deleting a partner orphans its contacts

- **WHEN** a partner referenced by a contact is deleted
- **THEN** the contact survives with its partner link cleared

#### Scenario: A referenced country cannot be deleted

- **WHEN** a country referenced by a contact is deleted
- **THEN** the delete is refused

#### Scenario: A marker that disagrees with the link is refused

- **WHEN** a transaction commits leaving a contact marked primary for a partner other than the one it is linked
  to, or for any partner while unlinked
- **THEN** the database refuses it

#### Scenario: Deleting a partner with a primary contact succeeds

- **WHEN** a partner that one of its contacts is marked primary for is deleted
- **THEN** the delete succeeds, the contact survives with both its partner link and its marker cleared, and no
  rule objects to the states passed through on the way

#### Scenario: A momentarily inconsistent row inside a transaction is allowed

- **WHEN** a transaction sets a contact's marker before setting its partner link, or clears one before the other
- **THEN** it commits, because the rule describes the state at commit and not each statement

#### Scenario: Two primaries for one partner are refused

- **WHEN** a write marks a second contact primary for a partner that already has one
- **THEN** the database refuses the write

#### Scenario: Moving the marker within a transaction succeeds

- **WHEN** one contact's marker is cleared and another's is set for the same partner in the same transaction
- **THEN** the transaction commits, regardless of the order the two writes reach the database

#### Scenario: Neither table has to be inserted first

- **WHEN** a partner and its contacts are written
- **THEN** no circular reference forces an ordering between the two tables
