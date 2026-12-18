## ADDED Requirements

### Requirement: A partner carries its assessment score

A partner SHALL carry its overall assessment score as a stored value, so that a list of partners can be ordered
by it without computing it per row.

The stored score SHALL be absent when the partner has no live ratings, and SHALL NOT be recorded as zero: zero
is a score somebody gave, absent is nobody having given one. It SHALL be returned on the partner read and on
each row of the partner list.

#### Scenario: A rated partner carries its score

- **WHEN** a partner with ratings is read
- **THEN** its assessment score is present and equals the overall score the assessment-score read returns

#### Scenario: An unrated partner carries no score

- **WHEN** a partner that has never been rated is read
- **THEN** its assessment score is absent rather than zero

### Requirement: The stored score always equals the computed score

The stored score SHALL be produced by the same arithmetic that computes the score on read — one definition of
the formula, used by both. The system SHALL NOT carry a second implementation of it.

For any partner, at any time outside an in-flight transaction, the stored score SHALL equal the overall score
that reading that partner's assessment score returns.

#### Scenario: Stored and computed agree after a rating

- **WHEN** a rating is recorded and the partner is then read both ways
- **THEN** the stored score and the computed overall score are equal

#### Scenario: Stored and computed agree after a retraction

- **WHEN** a rating is retracted and the partner is then read both ways
- **THEN** the stored score and the computed overall score are equal

#### Scenario: Stored and computed agree for a partner rated on a retired criterion

- **WHEN** a partner carrying ratings against a retired criterion is read both ways
- **THEN** the two agree, both counting the retired criterion's ratings

### Requirement: The score is recomputed with the write that changed it

The stored score SHALL be recomputed within the same transaction as the write that changed it, so that the
ratings and the score commit together or neither does. A committed rating SHALL NOT be able to exist alongside
a score that does not account for it.

Both writes that move the number SHALL trigger the recompute: recording a rating, and retracting one.

The system SHALL NOT rely on a scheduled job, a sweep, or an explicitly-invoked synchronisation to keep the
score current.

#### Scenario: Recording updates the score

- **WHEN** a rating is recorded for a partner
- **THEN** the partner's stored score reflects it as soon as the recording is committed

#### Scenario: Retracting updates the score

- **WHEN** a rating is retracted
- **THEN** the partner's stored score reflects its absence as soon as the retraction is committed

#### Scenario: A failed write leaves the score untouched

- **WHEN** recording a rating fails and the transaction is rolled back
- **THEN** the partner's stored score is unchanged

#### Scenario: The first rating moves the score off absent

- **WHEN** the first rating for a previously unrated partner is recorded
- **THEN** the partner's stored score changes from absent to that rating's value

#### Scenario: Retracting the last rating returns the score to absent

- **WHEN** the only live rating a partner has is retracted
- **THEN** the partner's stored score becomes absent rather than zero

### Requirement: Existing ratings are accounted for when the score is introduced

Partners rated before the stored score existed SHALL have it populated when it is introduced, so that an absent
score means "never rated" for every partner rather than "rated before the column existed" for some.

#### Scenario: A partner rated beforehand carries its score

- **WHEN** the stored score is introduced and a partner already had ratings
- **THEN** that partner's stored score is populated and equals what the read computes

#### Scenario: A partner never rated stays absent

- **WHEN** the stored score is introduced and a partner had no ratings
- **THEN** that partner's stored score is absent
