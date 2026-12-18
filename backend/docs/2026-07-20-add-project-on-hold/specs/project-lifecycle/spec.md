## ADDED Requirements

### Requirement: On-hold is a health flag orthogonal to the status machine

A project SHALL carry an `IsOnHold` boolean, born false, moved only through idempotent `Hold` and `Resume`
transitions — a human pause that is independent of the progress status. A project keeps whatever progress status
it has while on hold; being on hold SHALL NOT gate any status transition. Each of `Hold` and `Resume` SHALL raise
a same-module domain event (with a same-module handler); flipping to the state already held is a no-op that raises
nothing. The domain reads no clock — `nowUtc` is supplied by the handler.

#### Scenario: Holding a project

- **WHEN** `Hold` is called on a project that is not on hold
- **THEN** `IsOnHold` becomes true and a hold event is raised, the progress status unchanged

#### Scenario: Resuming a project

- **WHEN** `Resume` is called on a project that is on hold
- **THEN** `IsOnHold` becomes false and a resume event is raised

#### Scenario: Hold is idempotent

- **WHEN** `Hold` is called on a project already on hold
- **THEN** it stays on hold and no event is raised

### Requirement: Delayed is computed, never stored

A project SHALL report `IsDelayed` as a derived value, not a stored column: it is delayed when it has an end date,
that end is before now, and its status is not terminal (Completed, Rejected or Cancelled). An ongoing project (no
end date) SHALL never be delayed. The value SHALL be computed at read time against the current clock — never
persisted and never maintained by a background job.

#### Scenario: A past-end active project is delayed

- **WHEN** a project with an end date in the past has a non-terminal status
- **THEN** it reports `isDelayed` true

#### Scenario: An ongoing project is never delayed

- **WHEN** a project has no end date
- **THEN** it reports `isDelayed` false regardless of the clock

#### Scenario: A completed project is not delayed

- **WHEN** a project with a past end date is Completed
- **THEN** it reports `isDelayed` false
