## MODIFIED Requirements

### Requirement: Pause moves through its own endpoints; reads expose health

The system SHALL expose **one** endpoint for the pause axis — `POST /api/projects/{id}/pause` carrying
`{ isPaused, reason? }`, gated by `srm:projects.manage`, returning the whole project. `isPaused = true` pauses the
project with an optional reason; `isPaused = false` resumes it and any supplied reason is ignored. Pause does not
travel on the status endpoint — it is an orthogonal health axis, not a progress move. The acting user SHALL be
stamped from the current-user context, never the body. Pausing outside a live phase (Draft or terminal) SHALL be
rejected as a bad request. Every read of a project SHALL expose `isPaused`, the pause audit (`pauseReason`,
`pausedByUserId`, `pausedOnUtc` while paused), and the pause-aware `isDelayed` (computed at read time).

#### Scenario: Pausing via the endpoint

- **WHEN** the endpoint is called with `isPaused = true` on a live project
- **THEN** the project becomes paused and the response carries `isPaused` true, the pause audit, and its unchanged
  status

#### Scenario: Pausing without a reason is allowed

- **WHEN** the endpoint is called with `isPaused = true` and no reason
- **THEN** the project is paused with no reason recorded

#### Scenario: Resuming via the endpoint

- **WHEN** the endpoint is called with `isPaused = false` on a paused project
- **THEN** the project becomes running, the response carries `isPaused` false and the cleared audit, and any
  supplied reason is ignored

#### Scenario: Reads carry the health fields

- **WHEN** a project is read
- **THEN** the response carries `isPaused`, the pause audit, and a computed `isDelayed`

#### Scenario: Reading requires the read permission

- **WHEN** a user without `srm:projects.read` reads a project
- **THEN** the system denies the request
