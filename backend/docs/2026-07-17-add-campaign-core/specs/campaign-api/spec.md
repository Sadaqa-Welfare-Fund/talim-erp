## ADDED Requirements

### Requirement: Campaigns are reachable through a CRUD surface

The system SHALL expose endpoints to create a campaign, read one by id, list them, replace one in full, and move
one through its lifecycle.

Reads SHALL require `srm:campaigns.read`; writes SHALL require `srm:campaigns.manage`. Both keys SHALL be declared
in the module's permission manifest — the manifest is the only place a policy name is verifiable, endpoint policy
registration being a runtime call that no static check can see.

A failure SHALL be mapped to a problem response by the shared result mapper rather than by a hand-rolled status
switch.

#### Scenario: Creating a campaign

- **WHEN** an authorized user posts a valid campaign
- **THEN** the campaign is persisted and the response carries it whole, including its type reference

#### Scenario: Reading a campaign that does not exist

- **WHEN** a campaign id matches no row
- **THEN** the system responds not-found

#### Scenario: Unauthorized read denied

- **WHEN** a user without `srm:campaigns.read` requests a campaign
- **THEN** the system denies the request

#### Scenario: Unauthorized write denied

- **WHEN** a user without `srm:campaigns.manage` posts a campaign
- **THEN** the system denies the request

### Requirement: Creating a campaign accepts the core plus the optional attributes

A create SHALL require a name, a campaign type id, a start date and an end date, and SHALL accept the optional
description, manager id, and an initial status.

Format SHALL be rejected before the handler runs: an end date earlier than the start date is a validation
failure, produced by the period value object's `TryCreate`, the aggregate's `Create` being the backstop for a
caller that bypasses the pipeline. The type id's existence SHALL be checked in the handler against the
CampaignType repository — an unknown type id is a validation failure naming the field, not a database error.

The initial status SHALL default to Draft and SHALL be restricted to Draft or Active; any other value SHALL be
rejected. The manager id SHALL NOT be validated for existence — no user table exists to check against.

#### Scenario: End date before start date is rejected

- **WHEN** a create supplies an end date earlier than its start date
- **THEN** the request is rejected with a validation error and nothing is persisted

#### Scenario: Unknown campaign type id rejected as a validation failure

- **WHEN** a create names a campaign type id that no catalogue row matches
- **THEN** the request is rejected with a validation error naming the field, and nothing is persisted

#### Scenario: Initial status defaults to Draft

- **WHEN** a create supplies no status
- **THEN** the campaign is created in Draft

#### Scenario: An illegal initial status is rejected

- **WHEN** a create names Completed as the initial status
- **THEN** the request is rejected with a validation error

#### Scenario: A campaign is created without a manager

- **WHEN** a create supplies no manager id
- **THEN** the campaign is created with no manager, unvalidated

### Requirement: Editing a campaign replaces it in full

The system SHALL expose one full-replace edit. The supplied values become the campaign's complete state and an
omitted optional value clears it. The edit SHALL require the name, type, start date and end date, and SHALL accept
the optional description and manager id.

Status SHALL NOT be settable through the edit — the lifecycle is a guarded machine reached through its own
endpoint.

#### Scenario: Omitted optional value is cleared

- **WHEN** a campaign with a description is replaced by a payload carrying none
- **THEN** the campaign has no description

#### Scenario: Status is not settable through the edit

- **WHEN** an edit is submitted for a campaign
- **THEN** the campaign's status is whatever it was, the edit having no way to express one

#### Scenario: End date before start date is rejected on edit

- **WHEN** an edit supplies an end date earlier than its start date
- **THEN** the request is rejected and the campaign is unchanged

### Requirement: The lifecycle moves through its own endpoint

The system SHALL expose a dedicated endpoint to move a campaign's status, naming the target state. The legal moves
SHALL be enforced by the aggregate, and an illegal move SHALL be rejected as a bad request. The legal moves are:

```
Plan     : Draft → Planned
Activate : Draft | Planned → Active
Complete : Active → Completed
Reopen   : Completed → Active
Archive  : any non-archived state → Archived
Restore  : Archived → Active
```

Archiving SHALL be unconditional — it depends on nothing outside the campaign. Restoring an archived campaign
SHALL return it to Active regardless of the state it held before archiving.

#### Scenario: Completing an active campaign

- **WHEN** the status endpoint is called with Completed for an Active campaign
- **THEN** the campaign becomes Completed and the response carries the whole campaign

#### Scenario: Draft to Active directly

- **WHEN** the status endpoint is called with Active for a Draft campaign
- **THEN** the campaign becomes Active, the direct move being legal

#### Scenario: Illegal transition rejected

- **WHEN** the status endpoint is called with Completed for a Draft campaign
- **THEN** the request is rejected as a bad request and the status is unchanged

#### Scenario: Archiving is unconditional

- **WHEN** the status endpoint is called with Archived for a campaign in any non-archived state
- **THEN** the campaign becomes Archived

#### Scenario: Reopening a completed campaign

- **WHEN** the status endpoint is called with Active for a Completed campaign
- **THEN** the campaign returns to Active

#### Scenario: Unknown status rejected

- **WHEN** the status endpoint is called with a value naming no status
- **THEN** the request is rejected with a validation error

### Requirement: The campaigns list is filtered, paged and counted

The list SHALL accept a name search and filters by status, campaign types, and a date window, SHALL return a page
defined by a page number and size ordered by name, and SHALL carry a total count reflecting the filters rather
than the page.

Filtering by campaign types SHALL widen — campaigns whose type is **any** of those supplied — because a campaign
has exactly one type, so a conjunction would be unsatisfiable and empty every multi-value page.

The date window SHALL match by **overlap**: a campaign matches when its period intersects the window, each bound
applied independently. A start bound alone matches campaigns ending on or after it; an end bound alone matches
campaigns starting on or before it.

Archived campaigns SHALL be excluded by default and included only when the caller opts in through an
include-archived flag.

#### Scenario: Type filter widens

- **WHEN** the list is filtered by two campaign type ids
- **THEN** campaigns of either type are returned, and the result is not empty

#### Scenario: Date window matches by overlap

- **WHEN** the list is filtered by a date window
- **THEN** a campaign whose period spans the window is returned, not only those beginning or ending inside it

#### Scenario: Archived excluded by default

- **WHEN** the list is requested without the include-archived flag
- **THEN** no archived campaign appears

#### Scenario: Archived included on request

- **WHEN** the list is requested with the include-archived flag
- **THEN** archived campaigns appear alongside the rest

#### Scenario: Count reflects the filter, not the page

- **WHEN** a filtered list is requested with a page size smaller than the number of matches
- **THEN** the total count is the number of matching campaigns

#### Scenario: An unknown status filter is rejected

- **WHEN** the list is filtered by a status value naming no status
- **THEN** the request is rejected with a validation error
