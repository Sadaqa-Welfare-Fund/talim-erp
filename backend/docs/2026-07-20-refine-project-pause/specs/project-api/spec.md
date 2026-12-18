## RENAMED Requirements

- FROM: `### Requirement: On-hold moves through its own endpoint; reads expose health`
- TO: `### Requirement: Pause moves through its own endpoints; reads expose health`

## MODIFIED Requirements

### Requirement: Pause moves through its own endpoints; reads expose health

The system SHALL expose two endpoints for the pause axis, both gated by `srm:projects.manage` and both returning
the whole project: `POST /api/projects/{id}/pause` carrying `{ reason }` (required), and
`POST /api/projects/{id}/resume` carrying no body. Pause and resume do not travel on the status endpoint — they are
an orthogonal health axis, not a progress move. The acting user SHALL be stamped from the current-user context,
never the body. Pausing outside a live phase (Draft or terminal) SHALL be rejected as a bad request; a pause
without a reason SHALL be a validation error. Every read of a project SHALL expose `isPaused`, the pause audit
(`pauseReason`, `pausedByUserId`, `pausedOnUtc` while paused), and the pause-aware `isDelayed` (computed at read
time).

#### Scenario: Pausing via the endpoint

- **WHEN** the pause endpoint is called with a reason on a live project
- **THEN** the project becomes paused and the response carries `isPaused` true, the pause audit, and its unchanged
  status

#### Scenario: Pausing without a reason is rejected

- **WHEN** the pause endpoint is called with no reason
- **THEN** the request is rejected with a validation error and the project is not paused

#### Scenario: Resuming via the endpoint

- **WHEN** the resume endpoint is called on a paused project
- **THEN** the project becomes running and the response carries `isPaused` false and the cleared audit

#### Scenario: Reads carry the health fields

- **WHEN** a project is read
- **THEN** the response carries `isPaused`, the pause audit, and a computed `isDelayed`

#### Scenario: Reading requires the read permission

- **WHEN** a user without `srm:projects.read` reads a project
- **THEN** the system denies the request
