## MODIFIED Requirements

### Requirement: A project moves through a guarded approval-gated state machine

A project's status SHALL change only through named transitions on the aggregate, each enforcing the legal moves;
an illegal move SHALL be a business-rule violation (mapped to a 400 by the pipeline). Status SHALL NOT be settable
through create. A project is born Draft (the factory takes no status). The states use the app's vocabulary:

- `Submit`: Draft → Proposal
- `Approve`: Proposal → Planned (stamps the actor and time)
- `Reject`: Proposal → Rejected (stamps a reason)
- `Start`: Planned → InProgress
- `Complete`: InProgress → Completed
- `Cancel`: Draft | Proposal | Planned | InProgress → Cancelled (stamps a reason when one is given)

Rejected, Completed and Cancelled are terminal in V1 (no reopen/revert). Status SHALL move through a **single
status router** — `PUT /api/projects/{id}/status` carrying `{ status, reason? }` — that names the target and routes
it to the matching transition (target Planned is `Approve`, Rejected is `Reject`, InProgress is `Start`, etc.;
Draft is not a reachable target). A `reason` SHALL be **required only when the target is `Rejected`**; `Cancelled`
accepts an optional reason. The endpoint is gated by `srm:projects.manage`; the actor is stamped from
`ICurrentUserContext.LocalUserId` (a local Guid, no FK), never the body.

#### Scenario: A proposed project is approved (target Planned)

- **WHEN** the status router is called with target `Planned` on a Proposal project
- **THEN** the project's status becomes Planned and the approving actor and time are stamped

#### Scenario: Rejecting requires a reason

- **WHEN** the status router is called with target `Rejected` and no reason
- **THEN** the request is rejected with a validation error and the status is unchanged

#### Scenario: A proposed project is rejected with a reason

- **WHEN** the status router is called with target `Rejected` and a reason on a Proposal project
- **THEN** the project's status becomes Rejected and the reason is stamped

#### Scenario: Cancelling does not require a reason

- **WHEN** the status router is called with target `Cancelled` and no reason on a live project
- **THEN** the project's status becomes Cancelled

#### Scenario: An unreachable or illegal target is rejected

- **WHEN** the status router names `Draft`, or a target illegal from the current state
- **THEN** the request is rejected (a validation error for an unreachable target, a business-rule violation for an
  illegal move) and the status is unchanged

### Requirement: Each lifecycle transition raises a domain event

Every guarded transition, and creation, SHALL raise a same-module domain event; the data-carrying transitions
carry their actor and/or reason. The event **class names are action-based and unchanged** by the state rename (a
`ProjectSubmittedDomainEvent` produces the `Proposal` state); the domain reads no clock (`nowUtc` supplied by the
handler). Each event SHALL have a same-module `INotificationHandler`.

#### Scenario: Approve raises its event

- **WHEN** the router approves a project (target Planned)
- **THEN** the project registers its approved event carrying the project id, actor and timestamp

#### Scenario: Every lifecycle event has a handler

- **WHEN** the module is built
- **THEN** each lifecycle event has a same-module handler, so the build succeeds and the event dispatches on commit
