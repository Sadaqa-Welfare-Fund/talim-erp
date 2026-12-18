## ADDED Requirements

### Requirement: Editing a partner appends a record naming what was edited

A full-replace edit of a partner SHALL append exactly one `PartnerActivityLog` record, committed atomically with
the edit. The two partner edit commands are distinct acts and SHALL carry distinct actions:

- the profile edit → action `ProfileUpdated`
- the compliance edit → action `ComplianceUpdated`

The description SHALL name the fields the system detected as changed, in readable form, and SHALL NOT carry any
field **value**. A record that carries no values cannot disclose one, which is what keeps bank account numbers,
IBANs, e-mail addresses and phone numbers out of the audit trail by construction rather than by a filter.

Field names SHALL be derived from the property identifier — separating the words and dropping a trailing `Id` or
`UserId` — rather than looked up in a table of known fields, so a field added later reads correctly with no
further work. The description SHALL name at most five fields and SHALL summarise the remainder as a count, so it
cannot approach the log's bounded description length and be truncated mid-word.

#### Scenario: A profile edit names its changed fields

- **WHEN** a partner's name and website are changed through the profile edit and the command commits
- **THEN** exactly one row exists with action `ProfileUpdated` and a description naming those two fields

#### Scenario: A compliance edit is a distinct action

- **WHEN** a partner's compliance data is edited and the command commits
- **THEN** the row's action is `ComplianceUpdated`, not `ProfileUpdated`

#### Scenario: No value appears in the record

- **WHEN** an edit changes a partner's bank accounts, e-mail or address
- **THEN** no account number, IBAN, e-mail address, phone number or address line appears anywhere in the record

#### Scenario: Field names read as words

- **WHEN** the changed field is the property `PartnerTypeId`
- **THEN** the description names it "Partner Type"

#### Scenario: A long list is summarised

- **WHEN** more than five fields are detected as changed
- **THEN** the description names five and states the number remaining

### Requirement: An edit that only moves a field with its own event appends no second record

Some fields already raise a domain event of their own and already produce their own log row. Each aggregate SHALL
hold the list of its own such fields, and an edit SHALL exclude them before deciding whether to record.

For the partner, the excluded field is `DueDiligenceStatus`, which raises `PartnerDueDiligenceChangedDomainEvent`
and appends a `DueDiligenceChanged` row. The profile edit excludes nothing — none of its setters raises an event.

The two ways a detection list can end up empty mean different things and SHALL be treated differently:

- **detected nothing at all** — the change was invisible to detection (an owned value object, a collection). The
  edit happened; the record SHALL be written with a generic description.
- **detected something, and exclusion consumed all of it** — every detected field already has its own row. The
  record SHALL NOT be written.

#### Scenario: A compliance edit that only changes due diligence appends one row, not two

- **WHEN** a compliance edit changes only the due-diligence status
- **THEN** the log gains its `DueDiligenceChanged` row and no `ComplianceUpdated` row

#### Scenario: An edit detection cannot see still records the edit

- **WHEN** an edit changes only the partner's address, which detection cannot see
- **THEN** exactly one `ProfileUpdated` row is written, with a generic description naming no fields

#### Scenario: A mixed compliance edit records both

- **WHEN** a compliance edit changes the due-diligence status and the risk level together
- **THEN** the log gains a `DueDiligenceChanged` row and a `ComplianceUpdated` row naming the risk level
