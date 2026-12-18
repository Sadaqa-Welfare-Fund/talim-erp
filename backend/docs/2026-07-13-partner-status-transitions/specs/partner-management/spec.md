## ADDED Requirements

### Requirement: Partner status transitions

The system SHALL change a partner's status only through a dedicated endpoint `PUT /api/partners/{id}/status`, taking the target `PartnerStatus` name, gated by `srm:partners.manage`. The `Partner` aggregate SHALL own guarded transition methods (`Activate`, `Suspend`, `Archive`, `Restore`) that enforce the legal state machine and reject an illegal transition. Status SHALL NOT be settable through create or update — a partner is born `Draft` and only this endpoint mutates status.

The legal transitions are:
- `Activate`: `Draft` or `Suspended` → `Active`
- `Suspend`: `Active` → `Suspended`
- `Archive`: `Draft`, `Active`, or `Suspended` → `Archived`
- `Restore`: `Archived` → `Active`

#### Scenario: A legal transition succeeds

- **WHEN** a caller with `srm:partners.manage` requests a status change that is legal from the partner's current status (e.g. `Draft` → `Active`)
- **THEN** the partner's status is updated and the endpoint returns the updated partner

#### Scenario: An illegal transition is rejected

- **WHEN** a caller requests a status change that is not legal from the current status (e.g. `Suspend` a `Draft` partner)
- **THEN** the request is rejected with a validation problem and the status is unchanged

#### Scenario: An unknown status is rejected

- **WHEN** the requested target status is not a valid `PartnerStatus` name
- **THEN** the request is rejected with a validation problem

#### Scenario: A missing partner returns not found

- **WHEN** the status endpoint is called for an id that does not exist
- **THEN** the endpoint returns not found

#### Scenario: Status cannot be set on create

- **WHEN** a partner is created
- **THEN** its status is `Draft` regardless of any client input, and the create request has no status field
