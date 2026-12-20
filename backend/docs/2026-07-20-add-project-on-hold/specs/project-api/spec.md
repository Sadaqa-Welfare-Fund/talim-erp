## ADDED Requirements

### Requirement: On-hold moves through its own endpoint; reads expose health

The system SHALL expose `POST /api/projects/{id}/hold` carrying `{ isOnHold }`, gated by `srm:projects.manage`,
which holds the project when true and resumes it when false and returns the whole project. On-hold does not travel
on the status endpoint — it is an orthogonal health flag, not a progress move. Every read of a project SHALL
expose `isOnHold` (stored) and `isDelayed` (computed at read time).

#### Scenario: Holding via the endpoint

- **WHEN** the hold endpoint is called with `isOnHold = true`
- **THEN** the project becomes on hold and the response carries `isOnHold` true and its unchanged status

#### Scenario: Reads carry the health fields

- **WHEN** a project is read
- **THEN** the response carries `isOnHold` and a computed `isDelayed`

#### Scenario: Reading requires the read permission

- **WHEN** a user without `srm:projects.read` reads a project
- **THEN** the system denies the request
