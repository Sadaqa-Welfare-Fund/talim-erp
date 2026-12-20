## 1. Prerequisites

- [x] 1.1 Read `backend/AGENTS.md` §0 and §3 — rule #4 (bespoke repository per aggregate, never a raw
      `IRepository<T>` in a handler) and the one-folder-per-aggregate domain rule both bind this slice
- [x] 1.2 Read the `Note` slice end to end — aggregate, `INoteRepository`, `NoteConfiguration`, create and
      retract handlers, endpoints. It is the template for everything soft-delete and append-only here, and its
      XML docs carry the reasoning this change reuses rather than re-derives
- [x] 1.3 Read `add-assessment-criterion-catalogue`'s design (archived or active) for the rule this change
      depends on: a criterion is never deleted, so the FK from a rating always resolves
- [x] 1.4 Confirm the three seams exist and their exact shapes: `IUserDirectory.IsActiveUserAsync`,
      `ICurrentUserContext.LocalUserId` (`Guid?`), and `IAssessmentCriterionRepository`

## 2. Domain

- [x] 2.1 Add `Domain/PartnerAssessmentRatings/Aggregates/PartnerAssessmentRating.cs` —
      `SoftDeletableEntity, IAggregateRoot`, private parameterless ctor for EF, private ctor assigning `Id`,
      `PartnerId`, `AssessmentCriterionId`, `Score`, `Comment`, `RatedByUserId`
- [x] 2.2 Declare the bounds **once**: `MinRating = 1`, `MaxRating = 5`, `LowScoreCommentThreshold = 2`,
      `MaxCommentLength = 2000`. The validator reads these; no literal `5` or `2000` appears twice anywhere in
      the slice. `stored-value-bounds` requires the single declaration, and `SetSupplierRating` in `sadaqa_erp`
      is the counter-example to avoid
- [x] 2.3 `Create(partnerId, assessmentCriterionId, score, comment, ratedByUserId)` —
      `Guard.Against.Default` on the three ids, `Guard.Against.OutOfRange(score, …, MinRating, MaxRating)`,
      trim the comment and store `null` for blank. Guard that a score at or below the threshold carries a
      comment, so the invariant holds even if a caller bypasses the validator
- [x] 2.4 Do **not** add an `Update`. Document the absence in the aggregate XML doc as the rule it is:
      correcting a rating means retracting it and recording another, so an average over the history is
      reproducible. Cite `Note` and `sadaqa_erp`'s `PurchaseOrderNote`, which state the same
- [x] 2.5 Add `Specifications/PartnerAssessmentRatingByIdSpecification.cs` — plain LINQ by id so the global
      soft-delete filter applies. This is what makes retracting an already-retracted rating a deterministic
      404 rather than a change-tracker coin flip; `INoteRepository.GetVisibleByIdAsync` explains why the
      inherited `GetByIdAsync` is wrong here
- [x] 2.6 Add `Specifications/PartnerAssessmentRatingsListSpecification.cs` — filter by partner id, optional
      criterion id, `OrderByDescending(CreatedOnUtc).ThenByDescending(Id)`, `ApplyPaging`, `AsNoTracking()`.
      The id tie-break is not decoration: without it the order of two ratings written in the same transaction
      is undefined, and paging over an unstable order repeats and skips rows. Filters live in the spec, not the
      repository, so the count and the page describe the same query — `NotesListSpecification` states it
- [x] 2.7 Add `Domain.UnitTests/PartnerAssessmentRatingTests.cs` — create trims the comment and nulls a blank
      one, create rejects score 0 and 6 and accepts 1 and 5, create rejects a low score with no comment and
      accepts a high score with none, create rejects default ids, and there is no way to change score or
      comment after construction

## 3. Persistence

- [x] 3.1 Add `IPartnerAssessmentRatingRepository` in `Application/Contracts/Persistence` with
      `GetVisibleByIdAsync`, named and documented the same way `INoteRepository`'s is — the name has to say
      which of the two lookups you are getting. Add the EF implementation under `Infrastructure/Repositories`
- [x] 3.2 Add `Infrastructure/Persistence/Configurations/PartnerAssessmentRatingConfiguration.cs` — table
      `PartnerAssessmentRatings`, `Score` required, `Comment` nullable with max length from the aggregate
      const, `RatedByUserId` required with **no** foreign key (it names a user in the Identity module this
      DbContext cannot reach — existence is checked through `IUserDirectory`, exactly as `NoteConfiguration`
      documents for `AuthorUserId`)
- [x] 3.3 Configure both FKs — `Partners` and `AssessmentCriteria` — required, `OnDelete(Restrict)`. Neither
      can be deleted through the API, and neither should be removable out from under a recorded judgement
- [x] 3.4 Index `(PartnerId, AssessmentCriterionId)` — **not unique**. Comment it: repeated ratings of the same
      criterion are the feature, and the index exists to serve the partner list read and change #2's
      `GROUP BY AssessmentCriterionId`. Add an index on `RatedByUserId` only if a read needs it; do not add one
      speculatively
- [x] 3.5 Register the `DbSet` on `SrmDbContext` and the repository in `SrmModuleExtensions`
- [x] 3.6 Confirm the soft-delete wiring covers the new type — `SoftDeleteInterceptor` and
      `SoftDeleteQueryFilterConvention` are conventions, so verify rather than assume. `Note` was the first
      `SoftDeletableEntity` in SRM; this is the second, and the first to prove the convention generalises
- [x] 3.7 Generate the migration. Verify the diff creates only the new table plus its FKs and indexes, touches
      no existing table, and that the unique flag is absent from the composite index
- [x] 3.8 Add `Infrastructure.IntegrationTests/PartnerAssessmentRatingPersistenceTests.cs`: two ratings for the
      same partner and criterion both persist; a retracted rating disappears from a normal query and is still
      present under `IgnoreQueryFilters()` with `DeletedOnUtc`/`DeletedBy` set; deleting a partner or a
      criterion that has ratings is refused by the FK; the by-partner specification filters and orders as
      specified

## 4. API contracts

- [x] 4.1 Add `Requests/PartnerAssessmentRatingRequests.cs` —
      `CreatePartnerAssessmentRatingRequest(Guid AssessmentCriterionId, int Score, string? Comment)`. No
      partner id (it is in the route) and **no author** — document the absence, because a caller sending one
      needs to understand it is ignored rather than think it failed
- [x] 4.2 Add `Responses/PartnerAssessmentRatingResponse` — `Id`, `PartnerId`, `AssessmentCriterionId`,
      `Score`, `Comment`, `RatedByUserId`, plus the four audit members
- [x] 4.3 Add the route constants: `Create` and `List` nested under
      `{PartnerApiRoutes.Base}/{{partnerId:guid}}/assessment-ratings`, `Retract` flat at
      `/api/assessment-ratings/{{id:guid}}`. Note the prefix is `/api/`, not `/api/srm/` — only catalogues
      carry the module segment. Document the nested/flat asymmetry in the route class so it reads as the
      decision it is, the way `CatalogueApiRoutes.AssessmentCriteria` does

## 5. Application slice

- [x] 5.1 Add `Application/DTOs/PartnerAssessmentRatingDto.cs` mirroring the response shape
- [x] 5.2 `Commands/CreatePartnerAssessmentRating` — command carries partner id, criterion id, score, comment
      and the author resolved by the endpoint; `ITransactional`
- [x] 5.3 Validator: ids not empty, `Score` `InclusiveBetween(MinRating, MaxRating)` **reading the aggregate
      constants**, comment within `MaxCommentLength`, and comment required
      `When(c => c.Score <= LowScoreCommentThreshold)`. Everything here is stateless; anything needing a query
      belongs in the handler
- [x] 5.4 Handler, in this order, each check owned by the aggregate that owns the rule and asked through its
      bespoke repository: author is an active user (`IUserDirectory`) → partner exists and yields its
      `PartnerTypeId` (`IPartnerRepository`) → criterion exists, is active, and its `PartnerTypeId` matches
      (`IAssessmentCriterionRepository`). Partner missing is `NotFound`; the criterion failures are `Invalid`
      naming the criterion, because it is an input the caller fixes rather than the resource being addressed
- [x] 5.5 `Commands/RetractPartnerAssessmentRating` — load through `GetVisibleByIdAsync`; `null` → `NotFound`
      (covers both unknown and already-retracted); `currentUser.LocalUserId != rating.RatedByUserId` →
      `Forbidden`. Compare against a null actor rather than throwing, so an unresolved caller is refused rather
      than erroring — `RetractNoteCommandHandler` states the reasoning, including why 403 beats 404 here
- [x] 5.6 `Queries/ListPartnerAssessmentRatings` — `(Guid PartnerId, Guid? CriterionId, int PageNumber,
      int PageSize)` returning `Result<PaginationResult<PartnerAssessmentRatingDto>>`, driving the list
      specification. Returns `NotFound` when the partner does not exist, so an empty page means the partner has
      no ratings rather than that the partner is not there
- [x] 5.6b Add `ListPartnerAssessmentRatingsQueryValidator` bounding the page window the same way
      `ListNotesQueryValidator` does — `paged-query-bounds` requires the bounds be validated rather than
      trusted, including the offset that would overflow
- [x] 5.7 Add `Mappers/PartnerAssessmentRatingMappers.cs` — entity → DTO → response
- [x] 5.8 Add `Application.UnitTests/PartnerAssessmentRatingHandlerTests.cs`, modelled on `NoteHandlerTests`:
      create persists with the resolved author; create rejects a deactivated author; create rejects an unknown
      partner as not-found; create rejects a criterion of another partner type, a retired criterion and an
      unknown criterion, each as invalid naming the criterion; create allows the same partner and criterion
      twice; retract by the author succeeds; retract by somebody else is forbidden; retract of an unknown or
      already-retracted rating is not-found; list filters by criterion and orders newest first
- [x] 5.9 Add `Application.UnitTests/CreatePartnerAssessmentRatingCommandValidatorTests.cs` covering the
      conditional comment rule at each boundary — score 1 and 2 without a comment rejected, score 3 without a
      comment accepted, score 2 with a comment accepted — plus the range and length bounds

## 6. Endpoints

- [x] 6.1 `CreatePartnerAssessmentRatingEndpoint` — `Post` on the nested route, reads
      `Route<Guid>("partnerId")` and resolves the author from `ICurrentUserContext`, gated by
      `PermissionPolicy.For(SrmPermissions.Partners.Manage)`, tagged `Partners`. Responds `201 Created` with
      the created rating. Map `NotFound` and `Invalid` to their conventional statuses
- [x] 6.2 `ListPartnerAssessmentRatingsEndpoint` — `Get` on the nested route, optional `criterionId`,
      `pageNumber` and `pageSize` query parameters, returning `PaginationResult`, gated by
      `SrmPermissions.Partners.Read`
- [x] 6.3 `RetractPartnerAssessmentRatingEndpoint` — `Delete` on the flat route, gated by
      `SrmPermissions.Partners.Manage`, responds `204 No Content`. **Must** carry both a
      `ResultStatus.NotFound` arm and a `ResultStatus.Forbidden` arm — `RetractNoteEndpoint` is the shape, and
      the default `_` arm's parameterless `ToProblem()` is hardcoded to 500
- [x] 6.4 Summaries state the three things a caller cannot infer from the shape: a rating cannot be edited,
      only its author may retract it, and the criterion must belong to the rated partner's own type
- [x] 6.5 Run the architecture test project — the new endpoints must pass the existing fitness functions
      without any of them being weakened

## 7. Correct the stale references

- [x] 7.1 Update the XML comments in `Note.cs`, `Document.cs` and `DocumentType.cs` that send judgement fields
      to an aggregate named `Feedback`: the aggregate exists now and is called `PartnerAssessmentRating`.
      Comment-only edits — no behaviour changes

## 8. Explicitly not done

- [x] 8.1 No average, per-criterion or overall. No computation of any kind. That is
      `add-partner-assessment-score`
- [x] 8.2 No column on `Partner`, no recompute, no domain event, no sorting or filtering of the partner list.
      That is `add-partner-rating-sort`. **When it lands, it must recompute on retraction as well as on
      recording** — soft delete raises no event by itself, and the omission would leave the column silently
      wrong after every correction
- [x] 8.3 Do not touch `Partner`, `PartnerByIdSpecification`, or anything the `partner-aggregate-loading` spec
      covers. No navigation collection, no `Include`
- [x] 8.4 Do not touch `RiskLevel` or `DueDiligenceStatus`. They stay human-set
- [x] 8.5 No update endpoint, no hard delete, no uniqueness constraint on `(PartnerId, AssessmentCriterionId)`
- [x] 8.6 No new permission key. `srm:partners.read` / `srm:partners.manage` are reused, so the manifest is
      unchanged

## 9. Definition of done

- [x] 9.1 `dotnet build Talim.Erp.slnx` — zero warnings (`TreatWarningsAsErrors=true`)
- [x] 9.2 `dotnet test Talim.Erp.slnx` — all green; read the output rather than inferring success from a clean
      compile
- [x] 9.3 `openspec validate add-partner-assessment-rating` passes
- [x] 9.4 Grep the slice for a literal `5`, `2` or `2000` that should have been one of the declared constants —
      the single-declaration rule is the one this feature most needs to hold, and it is the one easiest to
      break while copying a validator
