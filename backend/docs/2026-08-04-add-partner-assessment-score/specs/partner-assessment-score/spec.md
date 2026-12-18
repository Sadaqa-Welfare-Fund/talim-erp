## ADDED Requirements

### Requirement: Read a partner's assessment score

The system SHALL return, for one partner, an overall score and a per-criterion breakdown, requiring
`srm:partners.read`. The read SHALL take no parameters beyond the partner it addresses, and SHALL return a
not-found result when that partner does not exist.

The breakdown SHALL carry, for each criterion, the criterion's id and name, its average, the number of ratings
that average rests on, and whether the criterion can currently receive a new rating. The average SHALL be
returned alongside its count so that a caller can distinguish an average resting on one rating from the same
average resting on twenty.

Criteria SHALL be ordered by name.

#### Scenario: Score returned for a rated partner

- **WHEN** an authorized user reads the score of a partner with ratings against two criteria
- **THEN** the system returns the overall score and both criteria, each with its name, average and rating count

#### Scenario: Unknown partner

- **WHEN** an authorized user reads the score of a partner id that does not exist
- **THEN** the system returns a not-found result

#### Scenario: Unauthorized read rejected

- **WHEN** a user without `srm:partners.read` reads a partner's score
- **THEN** the system denies the request

### Requirement: A criterion's average is the mean of all its live ratings

A criterion's average SHALL be the arithmetic mean of every rating recorded for that partner against that
criterion that has not been retracted, however long ago each was given. The system SHALL NOT weight recent
ratings more heavily, and SHALL NOT reduce the criterion to its most recent rating.

Averages SHALL be rounded to two decimal places.

#### Scenario: Every rating counts

- **WHEN** a partner has been rated 2, 2 and 5 on one criterion
- **THEN** that criterion's average is 3.00 and its rating count is 3

#### Scenario: A retracted rating leaves the average

- **WHEN** one of three ratings on a criterion is retracted
- **THEN** the average and the count reflect the remaining two, as though the retracted one had never been
  recorded

#### Scenario: A single rating is its own average

- **WHEN** a criterion carries exactly one rating of 4
- **THEN** its average is 4.00 and its rating count is 1

### Requirement: The overall score is the mean of the criterion averages

The overall score SHALL be the arithmetic mean of the per-criterion averages — each criterion contributing
once, regardless of how many ratings stand behind it. The system SHALL NOT compute it as the mean of every
individual rating, which would weight a criterion by how often it happened to be rated.

The overall score SHALL be derived from the same per-criterion averages the response carries, so the total and
the breakdown cannot disagree.

The overall score SHALL be rounded to two decimal places.

#### Scenario: Criteria weigh equally regardless of rating volume

- **WHEN** a partner has ten ratings of 5 on one criterion and one rating of 1 on another
- **THEN** the overall score is 3.00 — the mean of 5.00 and 1.00 — and not 4.64

#### Scenario: The total agrees with the breakdown

- **WHEN** a partner's score is read
- **THEN** the overall score equals the mean of the averages listed in the same response

### Requirement: Only recorded ratings enter the arithmetic

The score SHALL be computed from recorded ratings alone and SHALL NOT consult the criteria catalogue.

A criterion that has ratings SHALL contribute its average whether or not it is still active, and whether or not
it still belongs to the partner's current type. A criterion with no ratings SHALL be absent from the
arithmetic entirely: it SHALL NOT contribute a zero, and SHALL NOT enlarge the divisor.

Consequently, retiring a criterion, adding one, or changing a partner's type SHALL change no partner's already
recorded score.

#### Scenario: An unrated criterion does not drag the score down

- **WHEN** a partner's type has three active criteria and only one has been rated, at 5
- **THEN** the overall score is 5.00 rather than 1.67

#### Scenario: A retired criterion keeps counting

- **WHEN** a criterion carrying ratings is retired
- **THEN** the partner's overall score is unchanged and that criterion still appears with its average

#### Scenario: Adding a criterion changes no score

- **WHEN** a new criterion is added to a partner type
- **THEN** the overall score of every partner of that type is unchanged

#### Scenario: A partner with no ratings has no score

- **WHEN** an authorized user reads the score of a partner that has never been rated
- **THEN** the overall score is absent rather than zero, and the criteria carry no averages

### Requirement: The breakdown lists what has been rated and what can be rated

The criteria in the response SHALL be the union of two sets: the active criteria of the partner's current
type, and every criterion carrying at least one live rating for that partner. One read SHALL therefore serve
both the score panel and the form a user rates from.

Each criterion SHALL be marked as ratable exactly when a new rating against it would be accepted — that is,
when it is active and belongs to the partner's current partner type. A criterion that is retired, or that
belongs to a type the partner has since left, SHALL appear with its average and SHALL be marked as not
ratable.

#### Scenario: An unrated active criterion appears with no average

- **WHEN** a partner's type has a criterion nobody has rated yet
- **THEN** it appears in the breakdown, marked ratable, with no average and a rating count of zero

#### Scenario: A retired criterion with ratings appears as not ratable

- **WHEN** a criterion carrying ratings for this partner has been retired
- **THEN** it appears with its average and rating count, marked not ratable

#### Scenario: A criterion from the partner's former type appears as not ratable

- **WHEN** a partner has ratings against a criterion of the partner type it previously held
- **THEN** that criterion appears with its average, marked not ratable

#### Scenario: Ratable agrees with what recording accepts

- **WHEN** a criterion is marked ratable in the breakdown
- **THEN** recording a rating against it succeeds, and when it is marked not ratable, recording is refused
