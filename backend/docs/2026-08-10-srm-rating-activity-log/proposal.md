## Why

Recording or retracting a partner assessment rating is one of the most consequential acts a user performs against
a partner — it moves the partner's stored score — and today it leaves no trace in the partner's activity log. A
reader of the partner audit trail sees `Created`, `Activated`, `DueDiligenceChanged` and `Approved`, but a
judgement being entered or withdrawn is invisible. This is the cheapest of the known activity-log coverage gaps:
the domain events already exist and already have handlers, so closing it is additive.

## What Changes

- `PartnerAssessmentRatingRecordedDomainEvent` and `PartnerAssessmentRatingRetractedDomainEvent` carry the
  criterion id, the criterion name and the score alongside the partner id, so a log description can name the
  judgement without the log handler querying for it.
  - The criterion name is a **snapshot**, taken at the moment of the act. A criterion renamed or retired later
    does not rewrite history.
  - The recording path pays **no extra query**: `CreatePartnerAssessmentRatingCommandHandler` already loads the
    criteria into a dictionary to validate the submission.
  - The retraction path pays **one lookup** for the criterion name, added to
    `RetractPartnerAssessmentRatingCommandHandler`.
- Two new `INotificationHandler` classes append a `PartnerActivityLog` row per event, alongside the existing score
  projection handlers:
  - `AssessmentRatingRecorded` — `Rated 'Financial Controls' 4/5.`
  - `AssessmentRatingRetracted` — `Retracted rating of 'Financial Controls' (was 4/5).`
- Recording is a batch command: a submission of N ratings appends N rows, one per criterion judged. That is the
  intended granularity — which criteria were judged and how is the content worth keeping.

Not in scope: the pre-existing N-recomputes-per-batch behaviour of the score projector. This change neither
creates nor worsens it and deliberately leaves it alone.

No breaking changes. No migration — `PartnerActivityLogs` already exists and its shape is unchanged.

## Capabilities

### New Capabilities

None. This extends an existing capability rather than introducing one.

### Modified Capabilities

- `partner-activity-log`: the requirement "Every partner domain event appends exactly one log record" pins an
  explicit list of logged actions. This change extends that list with `AssessmentRatingRecorded` and
  `AssessmentRatingRetracted`, and states the description content each carries. Both are raised by the
  `PartnerAssessmentRating` aggregate rather than by `Partner` — the same shape the existing
  `PrimaryContactChanged` action already takes, where a different aggregate raises the event that writes the
  partner's row.

## Impact

**Domain** (`Services/Talim.Erp.Srm/Domain/PartnerAssessmentRatings/`)
- `Events/PartnerAssessmentRatingRecordedDomainEvent.cs` — payload widened
- `Events/PartnerAssessmentRatingRetractedDomainEvent.cs` — payload widened
- `Aggregates/PartnerAssessmentRating.cs` — `Create` and `Retract` pass the new values; `Retract` takes the
  criterion name as a parameter (the aggregate holds the id, not the name)

**Application** (`Services/Talim.Erp.Srm/Application/Features/PartnerAssessmentRatings/`)
- `Events/PartnerAssessmentRatingActivityLogHandlers.cs` — new, two handlers writing through
  `IPartnerActivityLogRepository`
- `Commands/CreatePartnerAssessmentRating/CreatePartnerAssessmentRatingCommandHandler.cs` — passes the criterion
  name it already holds
- `Commands/RetractPartnerAssessmentRating/RetractPartnerAssessmentRatingCommandHandler.cs` — resolves the
  criterion name through `IAssessmentCriterionRepository` and passes it to `Retract`

**Tests**
- `Talim.Erp.Srm.Domain.UnitTests` — the events carry the enriched payload
- `Talim.Erp.Srm.Application.UnitTests` — each handler appends one row with the expected action and description
- `Talim.Erp.Srm.Infrastructure.IntegrationTests` — rows commit atomically with the rating write

**Unaffected**: no API surface, no permission key, no migration, no frontend change. The partner activity tab
renders the new actions with no work, because its labels are derived from the action code rather than mapped
(`partner-audit-trail`).
