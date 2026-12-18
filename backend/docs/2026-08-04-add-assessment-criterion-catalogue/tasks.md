## 1. Prerequisites

- [x] 1.1 Read `backend/AGENTS.md` §0 and §3 before writing anything — rule #4 (bespoke repository per
      aggregate, handlers never depend on a raw `IRepository<T>`) and the one-folder-per-aggregate domain rule
      both bind this slice
- [x] 1.2 Read the `PartnerTypes` slice end to end (domain, specifications, repository, features, endpoints,
      contracts). It is the template: every file below has a counterpart there, and anything this change does
      differently is one of the two documented deviations, not improvisation
- [x] 1.3 Confirm `IPartnerTypeRepository.ExistsAsync(Guid, CancellationToken)` is still present — the create
      handler validates the parent through it and adds no persistence code of its own

## 2. Domain

- [x] 2.1 Add `Domain/Catalogues/AssessmentCriteria/Aggregates/AssessmentCriterion.cs` — `AuditableEntity,
      IAggregateRoot`, private parameterless ctor for EF, private ctor assigning `Id`, `PartnerTypeId`, `Name`,
      `IsActive`; `MaxNameLength = 120` as a slice-local const with the same XML-doc framing the other
      catalogues use
- [x] 2.2 `Create(Guid partnerTypeId, string name, bool isActive = true)` — `Guard.Against.Default` on the
      partner type id, `Guard.Against.NullOrWhiteSpace` on the name, trim the name
- [x] 2.3 `Update(string name, bool isActive)` — name and active state only. Document on the property that
      `PartnerTypeId` is immutable and why: reparenting would silently re-scope every rating recorded against
      the criterion
- [x] 2.4 Do **not** add `Activate()` / `Deactivate()`. The other eleven catalogues define them and a
      repository-wide search finds zero call sites; leave a one-line note in the aggregate saying the active
      state is set through `Update` so nobody "restores" the missing pair
- [x] 2.5 Add `Specifications/AssessmentCriteriaListSpecification.cs` — optional `partnerTypeId` filter,
      optional `activeOnly` filter, `OrderBy(Name)`, `AsNoTracking()`. Mirror
      `PartnerTypesListSpecification`; the two filters are the only difference
- [x] 2.6 Add `Specifications/AssessmentCriterionByNameSpecification.cs` — takes **partner type id and name**,
      case-insensitive. Deliberately no name-only variant: a name alone does not identify a criterion under
      composite uniqueness, and offering one would make the wrong lookup reachable
- [x] 2.7 Add `Specifications/AssessmentCriteriaByNamesSpecification.cs` — partner type id plus a set of names,
      for the bulk create's existing-name check in one query
- [x] 2.8 Add `Domain.UnitTests/AssessmentCriterionTests.cs` — create trims the name, create rejects an empty
      name and a default partner type id, update changes name and active state, update leaves `PartnerTypeId`
      untouched

## 3. Persistence

- [x] 3.1 Add `IAssessmentCriterionRepository : IRepository<AssessmentCriterion>,
      IReadRepository<AssessmentCriterion>` in `Application/Contracts/Persistence`, plus the EF implementation
      under `Infrastructure/Repositories`. Add only what the handlers actually need beyond the specifications
- [x] 3.2 Add `Infrastructure/Persistence/Configurations/AssessmentCriterionConfiguration.cs` — table
      `AssessmentCriteria`, `Name` max length from the aggregate const and required, `IsActive` required,
      `PartnerTypeId` required, `Ignore(DomainEvents)`
- [x] 3.3 Configure the FK to `PartnerTypes` with restrict-on-delete, and a **composite** unique index on
      `(PartnerTypeId, Name)` — not on `Name` alone. Comment the index with the reason: "Communication" must be
      creatable under more than one partner type
- [x] 3.4 Register the `DbSet` on the SRM `DbContext` alongside the other catalogues
- [x] 3.5 Generate the migration. Purely additive — verify the diff touches no existing table, and that it
      creates the FK and the composite index
- [x] 3.6 Add `Infrastructure.IntegrationTests` coverage: the same name persists under two different partner
      types, the same name twice under one partner type violates the index, and deleting a partner type that
      has criteria is refused by the FK

## 4. API contracts

- [x] 4.1 Add `Requests/AssessmentCriterionRequests.cs` — `CreateAssessmentCriterionItem(string Name)`,
      `CreateAssessmentCriteriaRequest : List<CreateAssessmentCriterionItem>` (bare top-level array, matching
      the other catalogues), and `UpdateAssessmentCriterionRequest(string Name, bool IsActive)`
- [x] 4.2 Add `Responses/AssessmentCriterionResponse` — `Id`, `PartnerTypeId`, `Name`, `IsActive` plus the four
      audit members. Carry `PartnerTypeId` and **not** `PartnerTypeName`: the consumer groups by id and already
      holds the partner types
- [x] 4.3 Add `CatalogueApiRoutes.AssessmentCriteria` — `Base = "/api/srm/catalogues/assessment-criteria"` for
      `List`, `Get` and `Update`, and a separate nested `Create` under
      `"/api/srm/catalogues/partner-types/{partnerTypeId:guid}/assessment-criteria"`. Document the asymmetry in
      the route class so it reads as a decision rather than an oversight
- [x] 4.4 Constrain the id-bearing templates to `{id:guid}`, consistent with the routes the partner slice
      already constrains

## 5. Application slice

- [x] 5.1 Add `Application/DTOs/AssessmentCriterionDto.cs` mirroring the response shape
- [x] 5.2 `Commands/CreateAssessmentCriteria` — command carries the partner type id plus the list of names.
      Handler: validate the parent through `IPartnerTypeRepository.ExistsAsync` and return
      `Result.Invalid` when it is unknown; load existing names for that partner type in one query; skip existing
      names case-insensitively and in-request duplicates; persist the remainder in one transaction
- [x] 5.3 `CreateAssessmentCriteriaCommandValidator` — partner type id not empty, list not empty, every item's
      name non-empty and within `MaxNameLength`. The aggregate guards the same things by throwing; validating
      here turns a bad payload into a 400 with a field message instead of a 500
- [x] 5.4 `Commands/UpdateAssessmentCriterion` — command carries id, name, active state; **no** partner type id.
      Handler returns `Result.NotFound` for an unknown id and `Result.Invalid` when the new name collides with
      another criterion **of the same partner type**, resolved through the by-name-within-type specification
- [x] 5.5 `Queries/GetAssessmentCriterion` — by criterion id alone, no partner type in the query
- [x] 5.6 `Queries/ListAssessmentCriteria` — `(Guid? partnerTypeId, bool? activeOnly)`, both optional, driving
      the list specification. Unfiltered it spans every partner type and includes retired rows
- [x] 5.7 Add `Mappers/AssessmentCriterionMappers.cs` — entity → DTO → response, same layering as
      `PartnerTypeMappers`
- [x] 5.8 Add `Application.UnitTests/AssessmentCriterionCatalogueHandlerTests.cs` modelled on
      `RedFlagCatalogueHandlerTests`: create skips existing names, create skips in-request duplicates, create
      under an unknown partner type is invalid, create allows a name that exists under a *different* partner
      type, update renames, update to a name taken within the same type is invalid, update to a name taken
      under a different type succeeds, update of an unknown id is not-found, list filters by partner type and
      by active state, list unfiltered returns retired rows
- [x] 5.9 The handler tests drive handlers directly, so `EfRepository.SaveChangesAsync` only stages —
      `TransactionBehavior` is not in the pipeline there. Call `context.SaveChangesAsync()` in the test where
      the assertion depends on a committed row

## 6. Endpoints

- [x] 6.1 `CreateAssessmentCriteriaEndpoint` on the nested create route — reads `Route<Guid>("partnerTypeId")`,
      body is the bare array, gated by `PermissionPolicy.For(SrmPermissions.Catalogues.Manage)`, tagged
      `Catalogues`, responds `201 Created` with no body. Map `Invalid` to `ToValidationProblem()` so an unknown
      partner type reads as a 400
- [x] 6.2 `ListAssessmentCriteriaEndpoint` on the flat base route — optional `partnerTypeId` and `activeOnly`
      query parameters, gated by `SrmPermissions.Catalogues.Read`
- [x] 6.3 `GetAssessmentCriterionEndpoint` and `UpdateAssessmentCriterionEndpoint` on the flat id routes, read
      and manage permissions respectively. Both **must** carry a `ResultStatus.NotFound` arm —
      `CatalogueEndpointResultMappingTests` matches on `Route<Guid>("id")` and fails the build without it, and
      the default `_` arm's parameterless `ToProblem()` is hardcoded to 500
- [x] 6.4 Endpoint summaries state the two deviations where a reader will meet them: that create is addressed
      under its partner type, and that create skips names already present under that partner type without
      reporting which
- [x] 6.5 Run `CatalogueEndpointResultMappingTests` and the architecture test project — the new endpoints must
      pass without the fitness functions being weakened

## 7. Explicitly not done

- [x] 7.1 Do **not** add an `assessmentCriterion` key to `GetCataloguesEndpoint`. That surface is the
      `{ id, name }` directory for pickers; a criterion is read against a partner type and its item shape has
      nowhere to carry the parent. Leave a note in the endpoint's XML doc, next to the existing `contactStatus`
      note, recording that criteria are deliberately absent
- [x] 7.2 Do not add a nested list route. `?partnerTypeId=` on the flat list already returns it
- [x] 7.3 Do not add `DisplayOrder`, `Weight`, `Scale` or `Description` columns. Listing is by name; the rating
      is a uniform unweighted 1–5
- [x] 7.4 Do not add a delete endpoint, and do not touch `Partner`, `PartnerType`, or any existing endpoint,
      contract or table

## 8. Definition of done

- [x] 8.1 `dotnet build Talim.Erp.slnx` — zero warnings (`TreatWarningsAsErrors=true`)
- [x] 8.2 `dotnet test Talim.Erp.slnx` — all green; read the output rather than inferring success from a clean
      compile
- [x] 8.3 `openspec validate add-assessment-criterion-catalogue` passes
- [x] 8.4 Re-run the repository-wide search for `.Activate()` / `.Deactivate()` call sites and confirm this
      change added neither the methods nor a caller
