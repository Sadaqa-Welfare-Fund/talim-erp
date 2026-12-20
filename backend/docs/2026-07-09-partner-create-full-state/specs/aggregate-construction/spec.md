## ADDED Requirements

### Requirement: Aggregates are constructed valid from their factory

The system SHALL construct an SRM aggregate to its full initial state through its `Create` factory, which takes the complete initial attribute set — using a domain parameter object when the field count warrants it — so the aggregate is valid the moment it exists. Attribute setters SHALL NOT be used to drive creation. Construction-time invariants (e.g. the "one official account" rule) SHALL be enforced inside the factory.

#### Scenario: Valid on birth

- **WHEN** a command handler creates an aggregate
- **THEN** it resolves the inputs, passes the full initial attribute set to `Create`, and the returned aggregate is already in its intended initial state without further attribute mutation

#### Scenario: Construction-time invariant

- **WHEN** the initial state includes items governed by an invariant (e.g. bank accounts with an official flag)
- **THEN** the factory enforces the invariant during construction (at most one official account), not only when a later behavioural method is called

### Requirement: Behavioural methods handle later transitions

The system SHALL keep state transitions and relationship changes as behavioural methods on the aggregate (e.g. approve/revoke, sign MOU, set due-diligence status, add bank account, rename, set a loose foreign key). These methods MUST remain distinct from creation and are the only way to mutate the aggregate after it exists.

#### Scenario: Transition after creation

- **WHEN** an already-created aggregate must change state (e.g. approved for new projects)
- **THEN** a dedicated behavioural method performs it, guarding its own invariants — creation does not expose attribute setters for this
