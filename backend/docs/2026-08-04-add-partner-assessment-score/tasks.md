## 1. Prerequisites

- [x] 1.1 Confirm `add-partner-assessment-rating` is applied — this change reads its aggregate, its
      `(PartnerId, AssessmentCriterionId)` index and its soft-delete filter, and adds no schema of its own
- [x] 1.2 Read `PartnerRepository.GetStatisticsAsync` and `ContactStatisticCounts` for the shape this follows:
      one repository method, grouping server-side, returning raw numbers with none of the response's decisions
      applied
- [x] 1.3 Re-read `CreatePartnerAssessmentRatingCommandHandler`'s two criterion checks. `isRatable` restates
      them, and task 5.5 asserts the two agree

## 2. Persistence

- [x] 2.1 Add `Application/Contracts/Persistence/CriterionRatingAggregate.cs` —
      `(Guid AssessmentCriterionId, decimal AverageScore, int RatingCount)`, documented as the raw shape:
      criteria with live ratings only, no names, no ordering, no rounding
- [x] 2.2 Add `GetCriterionAveragesAsync(Guid partnerId, CancellationToken)` to
      `IPartnerAssessmentRatingRepository`, returning the aggregates for one partner. Document that it returns
      nothing for a criterion with no ratings, and that this is correct rather than incomplete — an unrated
      criterion contributes nothing to the arithmetic
- [x] 2.3 Implement it as a server-side `GroupBy(r => r.AssessmentCriterionId)` with `Average` and `Count`,
      filtered to the partner. Do **not** call `IgnoreQueryFilters`: the global soft-delete filter excluding
      retracted ratings is the entire reason this change never mentions retraction
- [x] 2.4 Add `ListByIdsAsync(IEnumerable<Guid>, CancellationToken)` to `IAssessmentCriterionRepository` and
      implement it, mirroring `IPartnerTypeRepository.ListByIdsAsync` — including the empty-set short circuit
      and the note that it does **not** filter by `IsActive`, since a rating against a retired criterion must
      still read back with that criterion's name
- [x] 2.5 Add `Infrastructure.IntegrationTests` coverage for the aggregate against real Postgres: three ratings
      of 2, 2, 5 on one criterion average 3 with a count of 3; retracting one changes both; a criterion with no
      ratings is absent from the result; ratings of another partner are not included; the grouping runs
      server-side rather than by materialising rows

## 3. API contracts

- [x] 3.1 Add `Responses/PartnerAssessmentScoreResponse` — `PartnerId`, `OverallScore` (`decimal?`),
      `RatedCriterionCount`, and `Criteria`
- [x] 3.2 Add `PartnerAssessmentCriterionScoreResponse` — `AssessmentCriterionId`, `Name`, `IsRatable`,
      `AverageScore` (`decimal?`), `RatingCount`. Document why the count travels with the average: 4.5 from one
      rating and 4.5 from twenty are different claims
- [x] 3.3 Add `PartnerAssessmentRatingApiRoutes.Score` at `{PartnerBase}/../assessment-score` — resolve it as
      `{PartnerApiRoutes.Base}/{{partnerId:guid}}/assessment-score`. Keep it in the existing route class rather
      than starting a second one: it is the same feature's read

## 4. Application slice

- [x] 4.1 Add `Application/DTOs/PartnerAssessmentScoreDto.cs` and the per-criterion DTO mirroring the response
- [x] 4.2 `Queries/GetPartnerAssessmentScore` — `(Guid PartnerId)`, no other parameters, returning
      `Result<PartnerAssessmentScoreDto>`. No validator: there is no input beyond the route id
- [x] 4.3 Handler step 1 — load the partner through `IPartnerRepository.GetByIdAsync` for its `PartnerTypeId`;
      `null` → `NotFound`. The inherited key lookup reads the root row and no navigation, which is what this
      needs and all it needs
- [x] 4.4 Handler step 2 — the aggregates for the partner, and the active criteria of its current type
      (`AssessmentCriteriaListSpecification(partnerTypeId, activeOnly: true)`)
- [x] 4.5 Handler step 3 — the union. Every active criterion of the current type, plus every criterion id
      appearing in the aggregates. Resolve names for the whole union in one `ListByIdsAsync`; a criterion
      reached only through the aggregates is retired or belongs to a former type, so the by-type list cannot
      name it
- [x] 4.6 Handler step 4 — `IsRatable` = active **and** `PartnerTypeId` equals the partner's. Derive it from
      the loaded criterion, not from which list it came out of, so the flag states the rule rather than an
      artefact of the query
- [x] 4.7 Handler step 5 — round each average to 2 decimals, then compute `OverallScore` as the mean **of those
      same rounded averages**, also rounded to 2. Deriving the total from the values the response carries is
      what makes the breakdown and the total incapable of disagreeing; a second aggregate would drift
- [x] 4.8 `OverallScore` is `null` when no criterion has a rating — never `0`. Zero is a score somebody gave;
      absent is nobody having given one. Order the criteria by name
- [x] 4.9 Add `Mappers` entries for DTO → response, in the existing `PartnerAssessmentRatingMappers`
- [x] 4.10 Add `Application.UnitTests/PartnerAssessmentScoreHandlerTests.cs`: the macro example from the spec
      (ten 5s on one criterion, one 1 on another → 3.00, not 4.64); an unrated criterion does not drag the score
      down; a partner with no ratings has a null score; a retired criterion with ratings appears, counts, and is
      not ratable; a criterion of another partner type appears, counts, and is not ratable; an active unrated
      criterion appears ratable with a null average and count 0; the overall equals the mean of the listed
      averages; unknown partner is not-found; criteria come back ordered by name

## 5. Endpoint

- [x] 5.1 `GetPartnerAssessmentScoreEndpoint` — `Get` on the score route, gated by
      `PermissionPolicy.For(SrmPermissions.Partners.Read)`, tagged `Partners`, reading only
      `Route<Guid>("partnerId")`. Carry a `ResultStatus.NotFound` arm — the default `_` arm's parameterless
      `ToProblem()` is hardcoded to 500
- [x] 5.2 Summary states the three things a caller cannot infer from the shape: the overall is the mean of the
      criterion means rather than of the ratings; a criterion with no ratings is absent from the arithmetic
      rather than counted as zero; and the list includes criteria that can no longer be rated
- [x] 5.3 Run the architecture test project. This read is **not** paged and takes no page parameters, so it must
      not be discovered by `PagedQueryBoundsTests` — if the discovery count moves, the query was shaped wrongly
- [x] 5.4 Add a test asserting `isRatable` agrees with what recording accepts: drive
      `CreatePartnerAssessmentRatingCommandHandler` with a criterion the score marked ratable and assert
      success, and with one marked not ratable and assert it is refused. The flag restates a rule enforced
      elsewhere, and this is what keeps the restatement honest

## 6. Explicitly not done

- [x] 6.1 No migration, no column, no index. If one is being written, the change has gone wrong
- [x] 6.2 No column on `Partner`, no recompute, no domain event, no sorting or filtering of the partner list —
      that is `add-partner-rating-sort`, and it is where the two-write-path recompute (record **and** retract)
      has to be handled
- [x] 6.3 No banding of the score into a label. A bare number plus its rating count
- [x] 6.4 No trend, no time bucketing, no weighting by recency
- [x] 6.5 Do not touch `Partner`, `RiskLevel`, `DueDiligenceStatus`, or the rating write side
- [x] 6.6 Do not add this read to `statistics-api`. That capability describes the whole module and takes no
      parameters; this describes one partner

## 7. Definition of done

- [x] 7.1 `dotnet build Talim.Erp.slnx` — zero warnings (`TreatWarningsAsErrors=true`)
- [x] 7.2 `dotnet test Talim.Erp.slnx` — all green; read the output rather than inferring success from a clean
      compile
- [x] 7.3 `openspec validate add-partner-assessment-score` passes
- [x] 7.4 Grep the slice for a second place computing an average. There must be exactly one — the handler. A
      SQL `AVG` of `AVG`, or a mapper recomputing the total, is the legacy's defect returning
