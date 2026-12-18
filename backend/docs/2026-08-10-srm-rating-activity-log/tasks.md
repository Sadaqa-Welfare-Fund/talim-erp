## 1. Domain — widen the event payloads

- [x] 1.1 Add `AssessmentCriterionId`, `CriterionName` and `Score` to `PartnerAssessmentRatingRecordedDomainEvent`, and replace its "carries the partner id and nothing else" comment with the reason the payload grew (a second consumer that does not read the ratings)
- [x] 1.2 Add the same three values to `PartnerAssessmentRatingRetractedDomainEvent`, keeping its note about the soft-delete path intact
- [x] 1.3 In `PartnerAssessmentRating.Create`, pass the criterion id, the criterion name and the score into the recorded event; add `criterionName` as a required parameter and guard it with `Guard.Against.NullOrWhiteSpace`
- [x] 1.4 Change `PartnerAssessmentRating.Retract(nowUtc)` to `Retract(nowUtc, criterionName)` and pass the aggregate's own `AssessmentCriterionId` and `Score` into the retracted event; document why the name is a parameter (the aggregate holds the id, not the name)

## 2. Application — feed the names in

- [x] 2.1 In `CreatePartnerAssessmentRatingCommandHandler`, pass the criterion name from the existing `byId` dictionary into `PartnerAssessmentRating.Create` — no new query, no new dependency
- [x] 2.2 In `RetractPartnerAssessmentRatingCommandHandler`, inject `IAssessmentCriterionRepository`, resolve the criterion name for the loaded rating, and pass it to `Retract`; note in the handler comment that the lookup exists for the log description
- [x] 2.3 Decide the behaviour when the retract-path criterion lookup returns nothing (a criterion hard-deleted under a live rating): log a warning and fall back to a description without the name, rather than failing the retraction

## 3. Application — write the log rows

- [x] 3.1 Create `Application/Features/PartnerAssessmentRatings/Events/PartnerAssessmentRatingActivityLogHandlers.cs` with `PartnerAssessmentRatingRecordedActivityLogHandler` appending action `AssessmentRatingRecorded` through `IPartnerActivityLogRepository`
- [x] 3.2 Add `PartnerAssessmentRatingRetractedActivityLogHandler` in the same file appending action `AssessmentRatingRetracted`
- [x] 3.3 Compose the descriptions so the recorded row names the criterion and score and the retracted row reads as a withdrawal of the score that was given; pass the event's `OccurredOnUtc` as the row's `OccurredOnUtc` so the domain reads no clock

## 4. Tests — domain

- [x] 4.1 `Talim.Erp.Srm.Domain.UnitTests`: recording a rating raises a recorded event carrying the criterion id, the criterion name and the score
- [x] 4.2 Retracting raises a retracted event carrying the same three values, taken from the aggregate for the id and score and from the parameter for the name
- [x] 4.3 Update every existing test that calls `Create` or `Retract` for the changed signatures

## 5. Tests — application

- [x] 5.1 `Talim.Erp.Srm.Application.UnitTests`: the recorded handler appends exactly one row with action `AssessmentRatingRecorded` and a description naming the criterion and score
- [x] 5.2 The retracted handler appends exactly one row with action `AssessmentRatingRetracted` and a description reading as a withdrawal
- [x] 5.3 A three-entry submission appends three rows, one per criterion judged
- [x] 5.4 A submission refused for an unknown criterion appends no rows
- [x] 5.5 The retract handler falls back to a name-less description, and does not fail, when the criterion cannot be resolved

## 6. Tests — integration

- [x] 6.1 `Talim.Erp.Srm.Infrastructure.IntegrationTests`: recording a rating commits the rating and its log row in one transaction (drive the handler directly and call `context.SaveChangesAsync()` — `EfRepository.SaveChangesAsync` only stages)
- [x] 6.2 Retracting a rating commits the soft delete and its log row together
- [x] 6.3 A renamed criterion does not change the description already stored on an existing row

## 7. Verify

- [x] 7.1 `dotnet build Talim.Erp.slnx` clean — zero warnings (`TreatWarningsAsErrors=true`)
- [x] 7.2 `dotnet test Talim.Erp.slnx` all green
- [x] 7.3 Confirm the partner activity tab renders both new actions with derived labels ("Assessment Rating Recorded" / "Assessment Rating Retracted") without a frontend change, as `partner-audit-trail` requires
