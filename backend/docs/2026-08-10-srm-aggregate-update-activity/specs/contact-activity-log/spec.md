## ADDED Requirements

### Requirement: Editing a contact appends a record naming what was edited

A full-replace edit of a contact SHALL append exactly one `ContactActivityLog` record with action `Updated`,
committed atomically with the edit.

The description SHALL name the fields the system detected as changed, in readable form, and SHALL NOT carry any
field **value** — a contact's channels are its e-mail address, phone numbers and WhatsApp number, and a record
that carries no values cannot disclose them.

Field names SHALL be derived from the property identifier — separating the words and dropping a trailing `Id` or
`UserId` — rather than looked up in a table. The description SHALL name at most five fields and summarise the
remainder as a count.

#### Scenario: An edit names its changed fields

- **WHEN** a contact's name and job title are changed and the command commits
- **THEN** exactly one row exists with action `Updated` and a description naming those two fields

#### Scenario: No channel value appears in the record

- **WHEN** an edit changes a contact's e-mail, phone, WhatsApp or emergency contact
- **THEN** no address or number appears anywhere in the record

### Requirement: A contact edit that only changes the partner link appends no second record

`PartnerId` raises `ContactPartnerLinkChangedDomainEvent` and appends its own row. The contact SHALL exclude
`PartnerId` from the detected fields before deciding whether to record an edit.

The two ways a detection list can end up empty are distinguished as they are for every aggregate: detecting
nothing at all writes the generic row, while exclusion consuming everything writes nothing.

#### Scenario: Relinking alone appends one row, not two

- **WHEN** an edit changes only the contact's partner link
- **THEN** the log gains its partner-link row and no `Updated` row

#### Scenario: An edit detection cannot see still records the edit

- **WHEN** an edit changes only the contact's languages or additional e-mails, which detection cannot see
- **THEN** exactly one `Updated` row is written, with a generic description naming no fields

#### Scenario: Relinking alongside a rename records both

- **WHEN** an edit changes the partner link and the contact's name together
- **THEN** the log gains its partner-link row and an `Updated` row naming the name
