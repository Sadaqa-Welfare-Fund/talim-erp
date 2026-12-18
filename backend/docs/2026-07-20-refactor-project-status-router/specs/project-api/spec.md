## MODIFIED Requirements

### Requirement: The lifecycle moves through a single status router

The system SHALL move a project's status through **one** endpoint — `PUT /api/projects/{id}/status` carrying
`{ status, reason? }` — that names the target state and routes it to the matching guarded transition, replacing the
former per-transition command endpoints. The target `Draft` is not reachable (a project is born Draft). A `reason`
SHALL be required only when the target is `Rejected`; `Cancelled` accepts an optional reason; the other targets
ignore it. The endpoint SHALL require `srm:projects.manage`, stamp the actor from the current-user context (never
the body), and return the whole project. An illegal move SHALL be a bad request; an unreachable target
(`Draft`, or an unknown status name) SHALL be a validation error.

#### Scenario: Advancing the status

- **WHEN** the status router is called with a legal target (e.g. `Planned` on a Proposal project)
- **THEN** the project moves to that state, the actor/time are stamped where the transition stamps them, and the
  response carries the whole project

#### Scenario: Rejected requires a reason

- **WHEN** the router targets `Rejected` without a reason
- **THEN** the request is rejected with a validation error and the status is unchanged

#### Scenario: An illegal transition is a bad request

- **WHEN** the router targets a state illegal from the current one (e.g. `Completed` from `Draft`)
- **THEN** the request is rejected as a bad request and the status is unchanged

#### Scenario: Draft is not a reachable target

- **WHEN** the router names `Draft`
- **THEN** the request is rejected with a validation error
