## ADDED Requirements

### Requirement: Record a rating against an assessment criterion

The system SHALL allow an authorized user to record a rating for one partner against one assessment criterion,
carrying a whole-number score from 1 to 5 and an optional comment. Recording SHALL require the
`srm:partners.manage` permission and respond `201 Created` with the created rating.

One recorded rating SHALL represent a single act of judgement, not a completed assessment. The system SHALL NOT
model rounds, periods, or a notion of a partner being fully assessed, and SHALL NOT require that every
criterion of the partner's type be rated.

The bound on the score SHALL be declared once by the aggregate that owns it, and the command validator SHALL
reject an out-of-range score by reading that declaration rather than repeating the numbers.

#### Scenario: Rating recorded

- **WHEN** an authorized user records a score of 4 against a criterion of the rated partner's type
- **THEN** the system persists it and returns the rating with its id, partner, criterion, score, comment,
  author and audit metadata

#### Scenario: Score outside the range rejected

- **WHEN** an authorized user submits a score of 0, 6, or a non-integer
- **THEN** the system rejects the request with a validation error naming the score and persists nothing

#### Scenario: Unknown partner rejected

- **WHEN** the route names a partner id that does not exist
- **THEN** the system returns a not-found result

#### Scenario: Unauthorized recording rejected

- **WHEN** a user without `srm:partners.manage` attempts to record a rating
- **THEN** the system denies the request

### Requirement: A rating names a criterion of the rated partner's own type

The system SHALL accept a rating only when the named assessment criterion belongs to the partner type of the
partner being rated, and only when that criterion is active. A criterion belonging to another partner type
SHALL be rejected, as SHALL a retired one: retirement means the criterion is no longer asked, and a rating is a
new asking.

Ratings already recorded against a criterion that is later retired SHALL be unaffected — they are historical
fact and SHALL remain readable and countable.

#### Scenario: Criterion of another partner type rejected

- **WHEN** a user records a rating for an NGO partner naming a criterion that belongs to the Government Agency
  type
- **THEN** the system rejects the request with a validation error naming the criterion and persists nothing

#### Scenario: Retired criterion refused for new ratings

- **WHEN** a user records a rating naming a criterion of the partner's own type that has been retired
- **THEN** the system rejects the request with a validation error naming the criterion

#### Scenario: Unknown criterion rejected

- **WHEN** a user records a rating naming a criterion id that does not exist
- **THEN** the system rejects the request with a validation error naming the criterion

#### Scenario: Retiring a criterion leaves recorded ratings intact

- **WHEN** a criterion is retired after ratings have been recorded against it
- **THEN** those ratings remain readable and unchanged

### Requirement: A negative rating carries its evidence

The system SHALL require a comment when the score is 1 or 2, and SHALL accept a rating without one when the
score is 3 or above. A comment SHALL be bounded by a declared maximum length and SHALL be rejected by
validation when longer, rather than reaching the database.

#### Scenario: Low score without a comment rejected

- **WHEN** a user records a score of 2 with no comment
- **THEN** the system rejects the request with a validation error naming the comment and persists nothing

#### Scenario: Low score with a comment accepted

- **WHEN** a user records a score of 1 together with a comment
- **THEN** the system persists both

#### Scenario: High score without a comment accepted

- **WHEN** a user records a score of 5 with no comment
- **THEN** the system persists the rating with no comment

#### Scenario: Over-length comment rejected

- **WHEN** a comment longer than the declared maximum is submitted
- **THEN** the system rejects the request with a validation error and persists nothing

### Requirement: A partner may be rated on the same criterion repeatedly

The system SHALL allow any number of ratings for the same partner and criterion over time, with no uniqueness
constraint on that pair and no minimum interval between them. Each recorded rating SHALL stand as its own row
and SHALL NOT replace or amend an earlier one.

#### Scenario: Same criterion rated twice

- **WHEN** a partner already rated 2 on a criterion is rated 5 on the same criterion a week later
- **THEN** both ratings exist, each with its own author and timestamps, and neither is modified

#### Scenario: Same criterion rated twice on the same day

- **WHEN** two ratings are recorded for the same partner and criterion on the same day
- **THEN** both are persisted

### Requirement: Ratings are append-only

The system SHALL NOT offer any operation that edits a recorded rating's score or comment. Correcting a rating
SHALL mean retracting it and recording another, so a reader can trust that what a rating says is what was said.

#### Scenario: No update operation is exposed

- **WHEN** the partner assessment rating API surface is inspected
- **THEN** it offers recording, listing and retraction only, and no update

### Requirement: Retract a rating

The system SHALL allow the author of a rating to retract it, requiring `srm:partners.manage`. Retraction SHALL
mark the row deleted rather than removing it: the record survives while leaving every read, so it no longer
counts toward anything computed from ratings, and who retracted it and when are recorded.

Retraction SHALL be refused to anybody other than the author, with a forbidden result rather than a not-found
one — the caller can already read the rating in the list, so concealing its existence buys no secrecy and
withholds the one message that explains the refusal.

Retracting a rating that does not exist, or one already retracted, SHALL return a not-found result.

#### Scenario: Author retracts their own rating

- **WHEN** the author of a rating retracts it
- **THEN** the system marks it deleted, records the actor and the time, and responds with no content

#### Scenario: A retracted rating leaves every read

- **WHEN** a partner's ratings are listed after one of them was retracted
- **THEN** the retracted rating is absent from the response

#### Scenario: Somebody else's rating cannot be retracted

- **WHEN** a user who is not the author attempts to retract a rating
- **THEN** the system returns a forbidden result and the rating is unchanged

#### Scenario: Retracting twice is not found

- **WHEN** a user retracts a rating that has already been retracted
- **THEN** the system returns a not-found result

#### Scenario: Retracting an unknown rating is not found

- **WHEN** a user retracts a rating id that does not exist
- **THEN** the system returns a not-found result

### Requirement: The author is the authenticated caller

The system SHALL take the rating's author from the authenticated request and SHALL NOT accept it from the
request body. The author SHALL name an active user: a caller whose local user record exists but has been
deactivated SHALL be refused, because resolving an identity is not the same as being permitted to act. A
request with no resolvable local user SHALL NOT produce a rating.

#### Scenario: Author resolved from the request

- **WHEN** an authenticated, active user records a rating
- **THEN** the persisted rating names that user as its author

#### Scenario: Deactivated user refused

- **WHEN** a caller whose local user record is deactivated records a rating
- **THEN** the system rejects the request and persists nothing

#### Scenario: Author is not accepted from the payload

- **WHEN** a request body carries an author field
- **THEN** it does not determine the persisted author

### Requirement: List a partner's ratings

The system SHALL return the ratings recorded for one partner, requiring `srm:partners.read`, ordered most
recent first and optionally narrowed to a single criterion. Retracted ratings SHALL be excluded. Each entry
SHALL carry its criterion id so a caller can group the ratings by criterion.

The list SHALL be paged on the same terms as every other unbounded list in the module, and SHALL NOT return a
partner's whole rating history in one response: a partner accumulates ratings without bound, so an unpaged
read would grow forever. The page bounds SHALL be validated rather than trusted, as `paged-query-bounds`
requires.

#### Scenario: List a partner's ratings

- **WHEN** an authorized user lists the ratings of a partner that has several
- **THEN** the system returns a page of them most recent first, each carrying its criterion id, score, comment,
  author and audit metadata, alongside the total count

#### Scenario: Filter by criterion

- **WHEN** an authorized user lists a partner's ratings narrowed to one criterion
- **THEN** the system returns only that criterion's ratings, and the total count describes that filtered set

#### Scenario: A partner with no ratings

- **WHEN** an authorized user lists the ratings of a partner that has none
- **THEN** the system returns an empty page with a total count of zero

#### Scenario: Page bounds out of range rejected

- **WHEN** a caller requests a page size or page number outside the permitted bounds
- **THEN** the system rejects the request with a validation error rather than running the query

#### Scenario: Unauthorized listing rejected

- **WHEN** a user without `srm:partners.read` lists a partner's ratings
- **THEN** the system denies the request

### Requirement: Ratings do not load with a partner

A rating SHALL be its own aggregate root referencing its partner by id. Reading a partner, changing its status,
approving it, or any other operation returning a full partner SHALL NOT load that partner's ratings, whose
number grows without bound.

#### Scenario: Reading a partner does not load its ratings

- **WHEN** a partner carrying many ratings is read
- **THEN** the response is the partner as specified elsewhere, and no rating is loaded to produce it
