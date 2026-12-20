## MODIFIED Requirements

### Requirement: Every partner domain event appends exactly one log record

Each Partner domain event SHALL, through its same-module handler, append exactly one `PartnerActivityLog` record
describing the move. The record SHALL be written through the bespoke repository and SHALL commit atomically with
the state change that raised the event (staged on the module `DbContext`, flushed by the transaction behavior).
The logged actions SHALL cover the whole event surface:

- `PartnerCreatedDomainEvent` → action `Created`
- `PartnerActivatedDomainEvent` → `Activated`
- `PartnerSuspendedDomainEvent` → `Suspended`
- `PartnerArchivedDomainEvent` → `Archived`
- `PartnerRestoredDomainEvent` → `Restored`
- `PartnerMouSignedDomainEvent` → `MouSigned`
- `PartnerApprovedForNewProjectsDomainEvent` → `Approved`
- `PartnerApprovalRevokedDomainEvent` → `ApprovalRevoked`
- `PartnerDueDiligenceChangedDomainEvent` → `DueDiligenceChanged`
- `PartnerAssessmentRatingRecordedDomainEvent` → `AssessmentRatingRecorded`
- `PartnerAssessmentRatingRetractedDomainEvent` → `AssessmentRatingRetracted`

Two actions on this log are raised by a different aggregate, and the shape is the same in both cases: the log a
reader consults for a decision about a partner is the partner's, and moving where the decision is *stored* SHALL
NOT move where it is *recorded*.

- `PrimaryContactChanged`. The primary marker lives on the contact, so the contact raises the event, and its
  handler writes the partner's row as well as the contact's.
- `AssessmentRatingRecorded` / `AssessmentRatingRetracted`. A rating is its own aggregate, so
  `PartnerAssessmentRating` raises the events, and their handlers write the rated partner's row.

The record's `OccurredOnUtc` SHALL be the event's `OccurredOnUtc`. A rejected transition, or a no-op change, raises
no event, so it appends no record.

#### Scenario: A lifecycle transition appends a log row

- **WHEN** a partner is suspended and the command commits
- **THEN** exactly one activity-log row exists for that partner with action `Suspended` and the transition's
  timestamp

#### Scenario: A compliance transition appends a log row

- **WHEN** a partner's due-diligence status changes and the command commits
- **THEN** exactly one activity-log row exists for that partner with action `DueDiligenceChanged`

#### Scenario: Creation appends a log row

- **WHEN** a partner is created and the command commits
- **THEN** an activity-log row exists for that partner with action `Created`

#### Scenario: A rejected transition appends nothing

- **WHEN** a status change is rejected as a business-rule violation
- **THEN** no activity-log row is written, no event having been raised

#### Scenario: Choosing the primary contact appends a log row

- **WHEN** a partner's primary contact is changed and the command commits
- **THEN** exactly one activity-log row exists for that partner with action `PrimaryContactChanged`

#### Scenario: The primary-contact row survives the marker moving

- **WHEN** the primary contact changes, an event raised by the contact rather than by the partner
- **THEN** the partner's log still gains its `PrimaryContactChanged` row, and the contact's log gains its own

#### Scenario: Recording a rating appends a log row

- **WHEN** a rating is recorded against a partner and the command commits
- **THEN** exactly one activity-log row exists for that partner with action `AssessmentRatingRecorded`

#### Scenario: Retracting a rating appends a log row

- **WHEN** a rating is retracted and the command commits
- **THEN** exactly one activity-log row exists for that partner with action `AssessmentRatingRetracted`

#### Scenario: A rating row is written though the partner raised no event

- **WHEN** a rating is recorded, an event raised by the `PartnerAssessmentRating` aggregate rather than by the
  partner
- **THEN** the rated partner's log still gains its row

## ADDED Requirements

### Requirement: A rating log row names the criterion judged and the score given

The description of an `AssessmentRatingRecorded` or `AssessmentRatingRetracted` record SHALL name the assessment
criterion and the score, so a reader learns which judgement moved without opening the rating. A retraction SHALL
read as a withdrawal of the score that was given, not as a new judgement.

The criterion name SHALL be the name the criterion carried **at the moment of the act**, stored on the record
rather than resolved when the log is read. A criterion renamed, deactivated or reassigned afterwards SHALL NOT
change what an existing log row says.

#### Scenario: A recorded rating names its criterion and score

- **WHEN** a rating of 4 out of 5 is recorded against the criterion "Financial Controls"
- **THEN** the row's description names that criterion and that score

#### Scenario: A retracted rating reads as a withdrawal

- **WHEN** a rating of 4 out of 5 against "Financial Controls" is retracted
- **THEN** the row's description names the criterion and states the score that was withdrawn

#### Scenario: Renaming a criterion does not rewrite history

- **WHEN** an assessment criterion is renamed after ratings against it were logged
- **THEN** the existing log rows still show the criterion's former name

### Requirement: A batch of ratings appends one record per criterion judged

Recording ratings is a batch command. A submission naming several criteria SHALL append one record per criterion
judged, not one record for the submission. Which criteria were judged, and how, is the content the log exists to
keep, and collapsing them would discard it.

#### Scenario: A three-entry submission appends three rows

- **WHEN** a submission recording ratings against three criteria commits
- **THEN** three `AssessmentRatingRecorded` rows exist for that partner, one naming each criterion

#### Scenario: A refused submission appends nothing

- **WHEN** a submission is refused because one of its entries names an unknown criterion
- **THEN** no activity-log row is written for any entry in that submission
