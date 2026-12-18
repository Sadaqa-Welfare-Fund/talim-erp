# note-follow-up-task Specification

## Purpose

The rule joining a note to the task it causes: one note write may create one task atomically, that task inherits
the note's owner, the link is provenance written only by the note write, and a note about a task may not carry a
follow-up because a task cannot own a task. Neither `note-api` nor `task-api` owns this rule alone.

## ADDED Requirements

### Requirement: Writing a note may create one follow-up task in the same transaction

The system SHALL allow a note write to carry an optional follow-up request, and SHALL create exactly one task
from it. The note and the task SHALL be written in **one transaction**: both SHALL be persisted, or neither.

The follow-up request SHALL carry everything a task requires and nothing it does not: a title, a task type, a due
date, an assignee, and optionally a priority. It SHALL NOT carry an owner — the owner is inherited. It SHALL NOT
carry a description — the note is the description, and the link is what carries it.

The task type SHALL be verified to exist and the assignee SHALL be verified to name an **active** user, on the
same terms and with the same failures as a task created through the task endpoint. Priority, when absent, SHALL
default exactly as it does there. The system SHALL NOT derive priority from the incident flag: a caller who names
a priority SHALL have that priority used, whatever the note says about itself.

A note write carrying no follow-up request SHALL create no task and SHALL behave exactly as it did before.

#### Scenario: A note with a follow-up creates both records

- **WHEN** an authorized user writes a note against a partner with a follow-up naming a title, a task type, a due
  date and an assignee
- **THEN** the system persists the note and a task, together, and returns the note with its follow-up named

#### Scenario: A failed task reference writes nothing at all

- **WHEN** a note write carries a follow-up naming a task type that does not exist
- **THEN** the system rejects the request with a validation error naming the task type, and **no note is
  written** — the two records succeed or fail as one

#### Scenario: A deactivated assignee is rejected

- **WHEN** a note write carries a follow-up naming an assignee whose local user has been deactivated
- **THEN** the system rejects the request with a validation error naming the assignee, and writes nothing

#### Scenario: An incomplete follow-up is rejected

- **WHEN** a note write carries a follow-up missing its title, its task type, its due date or its assignee
- **THEN** the system rejects the request with a validation error naming the missing field, and writes nothing

#### Scenario: Priority is not derived from the incident flag

- **WHEN** a note marked as an incident carries a follow-up naming a low priority
- **THEN** the created task has the low priority the caller named

#### Scenario: A note with no follow-up creates no task

- **WHEN** an authorized user writes a note carrying no follow-up request
- **THEN** the system persists the note alone, and no task is created

### Requirement: The follow-up task inherits the note's owner

The follow-up task SHALL be owned by the same record the note is about. The follow-up request SHALL offer no way
to name a different owner.

A note and the task it caused are about the same thing. Letting the caller name a second owner would produce two
records that can disagree about their subject, and would add a decision to a form whose answer is already known.

#### Scenario: A note about a partner produces a task about that partner

- **WHEN** a note is written against a partner with a follow-up
- **THEN** the created task references that partner and no other owner

#### Scenario: A note about a contact produces a task about that contact

- **WHEN** a note is written against a contact with a follow-up
- **THEN** the created task references that contact and no other owner

### Requirement: A note about a task cannot carry a follow-up

The system SHALL refuse a note write that names a **task** as its owner and also carries a follow-up request,
reporting a validation error and writing nothing.

A note attaches to five owner kinds; a task attaches to four. A task cannot own a task, so a note about a task
has no owner to pass on. The system SHALL refuse rather than relocate: inheriting the source task's own owner
would file the follow-up against a different record than the note, with nothing on either record explaining why.

This SHALL be enforced by the write surface itself. A client that hides the option is a courtesy, not the rule.

#### Scenario: A follow-up on a note about a task is refused

- **WHEN** an authorized user writes a note against a task, carrying a follow-up request
- **THEN** the system rejects the request with a validation error, and writes neither the note nor a task

#### Scenario: A note about a task with no follow-up is unaffected

- **WHEN** an authorized user writes a note against a task carrying no follow-up request
- **THEN** the note is persisted as before

### Requirement: The follow-up link is provenance, written only by the note write

The link between a note and its follow-up SHALL be held by the **task**, naming the note that caused it. It SHALL
be set when the pair is created and SHALL never change afterwards.

The task write surface SHALL NOT accept this link. Provenance is asserted by the act that created the pair, not
claimed by a caller afterwards — a task that could name any note as its cause would let a caller fabricate a
relationship the note never produced, and nothing could tell the two apart.

The link SHALL survive the note being retracted. Retraction hides a note from every read but leaves the row, so
the task keeps naming the note that caused it whether or not that note is still readable.

#### Scenario: The created task names its source note

- **WHEN** a note with a follow-up is written
- **THEN** the created task carries the note's identifier as its source

#### Scenario: The task endpoint cannot claim a source note

- **WHEN** a client creates a task through the task endpoint
- **THEN** no source note is recorded, whatever the payload contains

#### Scenario: Retracting the note leaves the task intact

- **WHEN** a note that caused a follow-up is retracted
- **THEN** the task remains, still naming that note

### Requirement: A note's record that a follow-up was required outlives the task

Whether a follow-up was required SHALL be recorded **on the note**, not derived from whether a task points at it.

A note is a record of fact, and "a follow-up was required" is a fact stated when the note was written. Deriving
it would make a historical assertion depend on another aggregate's present state, and would silently rewrite what
the note said if the task were ever removed.

A note that required a follow-up but has no task to show for it SHALL therefore be representable, and SHALL be
reported as exactly that rather than as a note that required nothing.

#### Scenario: A required follow-up with no surviving task

- **WHEN** a note recorded a required follow-up and no task names it as their source
- **THEN** the note still reports that a follow-up was required, and reports no follow-up task
