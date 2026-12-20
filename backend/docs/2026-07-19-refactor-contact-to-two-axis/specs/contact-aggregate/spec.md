## MODIFIED Requirements

### Requirement: A contact is born active

A contact SHALL be created active (`IsActive = true`). Activeness SHALL NOT be settable through the factory or
through any update — a contact is always born active, and its active flag moves only through the dedicated
transitions.

#### Scenario: A new contact is active

- **WHEN** a contact is created
- **THEN** the contact's `IsActive` flag is true

#### Scenario: Activeness is not a create input

- **WHEN** a contact is created
- **THEN** there is no parameter by which the caller can make it born inactive

### Requirement: Activeness is a two-state flag moved by named transitions

A contact's activeness SHALL be modelled as a `bool IsActive`, not a status enum, matching the directory
(`Supplier`) precedent rather than the rich-aggregate status machine. It SHALL move only through two named
transitions:

- `Activate`: sets `IsActive` to true
- `Deactivate`: sets `IsActive` to false

Both transitions SHALL be idempotent — activating an active contact or deactivating an inactive one is a no-op,
not a rejected move. Neither transition SHALL raise a domain event and neither SHALL read the clock: a directory
flip is not an auditable ceremony. There SHALL be no third state; a `Suspended` concept SHALL NOT exist.

#### Scenario: Deactivating an active contact

- **WHEN** `Deactivate` is called on an active contact
- **THEN** the contact's `IsActive` flag is false

#### Scenario: Reactivating an inactive contact

- **WHEN** `Activate` is called on an inactive contact
- **THEN** the contact's `IsActive` flag is true

#### Scenario: Transitions are idempotent

- **WHEN** `Activate` is called on a contact that is already active
- **THEN** the contact stays active and no error is raised

#### Scenario: No domain event on an activeness change

- **WHEN** a contact is activated or deactivated
- **THEN** no domain event is raised

### Requirement: Contact type and channel are code-defined closed sets

Contact type and contact channel SHALL be modelled as SmartEnums implementing the catalogue marker interface,
with no database table. They are closed sets defined in code, unlike Country, Language and PartnerType, which are
editable catalogue aggregates with rows. Activeness is not among them — it is a boolean, not a closed set with a
lookup.

Their identity in a payload SHALL be the member's code, not a row id.

#### Scenario: Enum members carry a code and a display name

- **WHEN** a contact type or channel member is projected for a client
- **THEN** it exposes its code as its id and its display name for presentation

## REMOVED Requirements

### Requirement: Status changes through guarded named transitions

**Reason**: Contact is a directory record, not a rich aggregate; its lifecycle collapses to a two-state
`IsActive` flag (`contact-aggregate`'s new "Activeness is a two-state flag" requirement), matching the `Supplier`
precedent. The three-state `Active | Inactive | Suspended` machine conflated visibility with progress, and
`Suspended` carried no branching rule.

**Migration**: `Activate` keeps its name but now sets `IsActive = true` unconditionally; `Deactivate` sets
`IsActive = false` (absorbing the former `Inactive`); `Suspend` is deleted. Any contact previously `Suspended`
becomes `IsActive = false`.
