## ADDED Requirements

### Requirement: A seam reports which properties of a tracked aggregate are dirty

The system SHALL expose an application-layer seam that, given an aggregate instance the module is currently
tracking, returns the names of the properties whose values differ from the ones loaded. The seam SHALL return
property names only and SHALL NOT return, expose or copy any property **value** — neither the loaded one nor the
pending one.

The seam SHALL live in the Application layer as a contract and be implemented in Infrastructure over the module
`DbContext`, so no handler references an EF type. It SHALL be safe to call after the aggregate has been mutated
and before the write is staged.

#### Scenario: A changed property is reported

- **WHEN** a tracked aggregate has one of its scalar properties set to a different value and the seam is asked
- **THEN** the returned list contains that property's name

#### Scenario: An unchanged property is not reported

- **WHEN** a tracked aggregate has a property set to the value it already held
- **THEN** the returned list does not contain that property's name

#### Scenario: An untouched aggregate reports nothing

- **WHEN** a tracked aggregate is asked before anything is set on it
- **THEN** the returned list is empty

#### Scenario: No value ever leaves the seam

- **WHEN** any property changes, whatever its type
- **THEN** the seam's result carries names alone, and neither the previous nor the new value is obtainable
  through it

### Requirement: The seam sees the root entry only, and says so

The seam reads the aggregate's own entry. It SHALL therefore report changes to the root's own scalar properties
and SHALL NOT report changes confined to multi-column owned types or to child collections — those are separate
change-tracker entries.

The boundary is one column versus several, not primitives versus value objects. A value object mapped through a
converter to a **single** column — an e-mail address, a phone number, a closed-set enum — is a scalar of the
root and SHALL be reported like any other, by name.

This limit is a documented property of the contract, not a defect to be worked around by callers. A caller SHALL
NOT infer "nothing changed" from an empty result; an empty result means "nothing was detected", and the two are
different claims.

#### Scenario: A change inside a multi-column owned type is not detected

- **WHEN** only a multi-column owned type of the aggregate is replaced (an address, a period)
- **THEN** the seam returns an empty list, the root entry carrying no modified scalar

#### Scenario: A single-column value object is detected

- **WHEN** only a value object stored in one column is replaced (an e-mail address, a phone number)
- **THEN** the seam reports that property's name, and reports the name alone

#### Scenario: A change to a child collection is not detected

- **WHEN** only a collection the aggregate owns or references is replaced (operating countries, bank accounts,
  red flags, additional e-mails)
- **THEN** the seam returns an empty list

#### Scenario: A mixed edit reports the part it can see

- **WHEN** an edit changes both a scalar on the root and a multi-column owned type
- **THEN** the seam returns the scalar's name, and the result does not claim to be the whole edit

### Requirement: The seam answers without querying the database

Asking the seam SHALL cost no database round trip. It reads state the module's change tracker already holds for
an aggregate loaded on the current unit of work.

#### Scenario: Asking issues no query

- **WHEN** the seam is asked about a tracked aggregate
- **THEN** no database round trip is issued as a result of the call
