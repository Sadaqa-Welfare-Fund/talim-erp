## ADDED Requirements

### Requirement: Editing a campaign appends a record naming what was edited

A full-replace edit of a campaign SHALL append exactly one `CampaignActivityLog` record with action `Updated`,
committed atomically with the edit.

The description SHALL name the fields the system detected as changed, in readable form, and SHALL NOT carry any
field **value**. Field names SHALL be derived from the property identifier — separating the words and dropping a
trailing `Id` or `UserId` — rather than looked up in a table. The description SHALL name at most five fields and
summarise the remainder as a count.

#### Scenario: An edit names its changed fields

- **WHEN** a campaign's name and description are changed and the command commits
- **THEN** exactly one row exists with action `Updated` and a description naming those two fields

#### Scenario: The record carries names, not values

- **WHEN** a campaign's name is changed
- **THEN** neither the former nor the new name appears in the record

### Requirement: A campaign edit that only changes the manager appends no second record

`ManagerUserId` raises `CampaignManagerAssignedDomainEvent` and appends its own row. The campaign SHALL exclude
`ManagerUserId` from the detected fields before deciding whether to record an edit.

Detecting nothing at all writes the generic row; exclusion consuming everything writes nothing.

#### Scenario: Reassigning the manager alone appends one row, not two

- **WHEN** an edit changes only the campaign's manager
- **THEN** the log gains its manager-assigned row and no `Updated` row

#### Scenario: An edit detection cannot see still records the edit

- **WHEN** an edit changes only the campaign's period, held as an owned value object detection cannot see
- **THEN** exactly one `Updated` row is written, with a generic description naming no fields

#### Scenario: Reassigning alongside a rename records both

- **WHEN** an edit changes the manager and the campaign's name together
- **THEN** the log gains its manager-assigned row and an `Updated` row naming the name
