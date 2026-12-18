# note-persistence Specification (delta)

## MODIFIED Requirements

### Requirement: Note aggregate and its stored shape

The system SHALL persist a note as an aggregate root carrying a body, an author user id, five optional owner
references, **two boolean facts about what was observed**, and the central audit columns.

The body SHALL be bounded at 2000 characters. The author SHALL be a required identifier carrying **no** foreign
key — it names a user in another module — and SHALL be a field of the aggregate rather than a reading of the
audit column, so authorship is an invariant the domain enforces rather than a trace of who saved the row.

A note SHALL record whether it describes an **incident**, and whether a **follow-up was required**. Both SHALL
default to false, SHALL be set when the note is created, and SHALL have no setter afterwards — like everything
else on this append-only aggregate, they are what was said at the time and are never revised.

A note SHALL carry no title, no category and no rating. **A note carries no judgement that feeds a computed
score**, which is the rule those three answer to: `category`, `rating` and `ratingScore` belong to
`PartnerAssessmentRating`, whose own reason for existing is that the legacy schema conflated the two into one
table and paid for it with a score column computed five different ways.

This requirement previously read *"A note SHALL carry no title, no category, no rating and no follow-up."* The
follow-up clause is **deliberately reversed**, and the rule narrowed rather than deleted. The incident flag and
the follow-up flag feed no score and produce no rating; they are properties of the observation — what was seen,
and whether it needed chasing — not judgements of the record the note is filed against. The counter-argument is
recorded rather than dismissed: somebody decided the observation was an incident, so it is a judgement of a kind.
The narrower rule is why it is accepted anyway, and any future field claiming the same exemption SHALL be tested
against it: does it feed a number?

#### Scenario: A note round-trips through the database

- **WHEN** a note is persisted and read back in a new context
- **THEN** its body, author and owner reference are unchanged

#### Scenario: The two flags round-trip

- **WHEN** a note recorded as an incident requiring a follow-up is persisted and read back in a new context
- **THEN** both flags are unchanged

#### Scenario: The flags default to false

- **WHEN** a note is created without naming either flag
- **THEN** it is persisted as neither an incident nor requiring a follow-up

#### Scenario: The flags cannot be changed after creation

- **WHEN** a caller looks for a way to mark an existing note as an incident, or to clear its follow-up flag
- **THEN** none is offered — the aggregate exposes no setter for either

#### Scenario: A note owned by a task round-trips

- **WHEN** a note referencing a task is persisted and read back in a new context
- **THEN** its task reference is unchanged and its other four owner references are absent

#### Scenario: A note cannot exist without an author

- **WHEN** a note is constructed with no author
- **THEN** the aggregate refuses it

#### Scenario: A note cannot exist without a body

- **WHEN** a note is constructed with a blank body
- **THEN** the aggregate refuses it

#### Scenario: Audit columns are stamped centrally

- **WHEN** a note is written
- **THEN** its creation timestamp and the acting user are recorded without the domain setting them
