## 1. Application — repository contracts

- [x] 1.1 Add a distinct-actions method to `IPartnerActivityLogRepository`, documenting that the codes are read from the rows rather than declared — a declared list would rot against the ~40 literal call sites that write them
- [x] 1.2 Same on `IContactActivityLogRepository`
- [x] 1.3 Same on `ICampaignActivityLogRepository`
- [x] 1.4 Same on `IProjectActivityLogRepository`
- [x] 1.5 Same on `ITaskActivityLogRepository`

## 2. Infrastructure — the distinct projection

- [x] 2.1 Implement the five as direct EF projections so the `DISTINCT` runs in the database, following `PartnerAssessmentRatingRepository.GetCriterionAveragesAsync`
- [x] 2.2 Record beside the first one why it bypasses the specification layer: Ardalis 9.3.1 has no `Distinct()`, and `PostProcessingAction` deduplicates in memory after materialising every row
- [x] 2.3 Confirm the generated SQL is a `SELECT DISTINCT` over the action column and not a full materialisation

## 3. Application — the catalogue query

- [x] 3.1 `InteractionActionDto`: the code and the entity types recording it, typed as `SrmModule` names
- [x] 3.2 `GetInteractionActionsQuery` — no parameters, and say in its documentation why: it describes the vocabulary, not the current feed
- [x] 3.3 Handler — dispatch the five distinct reads, merge into one code-to-types map, sort by code ascending
- [x] 3.4 No validator: there is nothing to validate. Confirm this does not trip the paged-query arch tests, which only cover reads carrying a page

## 4. API surface

- [x] 4.1 `InteractionApiRoutes.Actions` beside `List`
- [x] 4.2 `InteractionActionResponse` in `Shared/Talim.Erp.ApiContracts/Srm/Responses/`
- [x] 4.3 `GetInteractionActionsEndpoint`, gated by `PermissionPolicy.For(SrmPermissions.Interactions.Read)` through the same using alias the feed endpoint uses

## 5. Tests — the merge

- [x] 5.1 A code recorded by several logs comes back once
- [x] 5.2 A code recorded by one log names only that entity type
- [x] 5.3 A code recorded by two logs names both
- [x] 5.4 The codes come back sorted, and repeating the request returns the same order
- [x] 5.5 No activity at all returns an empty list rather than an error
- [x] 5.6 Every entity type named is a value the feed's `entityTypes` filter accepts

## 6. Tests — integration and permission

- [x] 6.1 `Talim.Erp.Srm.Infrastructure.IntegrationTests`: the distinct read returns exactly the codes the logs hold, against real Postgres
- [x] 6.2 An action recorded once long ago is still returned — the catalogue is not narrowed by recency
- [x] 6.3 The catalogue permission is the feed's, and is none of the per-resource permissions

## 7. Verify

- [x] 7.1 `dotnet build Talim.Erp.slnx` clean — zero warnings (`TreatWarningsAsErrors=true`)
- [x] 7.2 `dotnet test Talim.Erp.slnx` all green
- [x] 7.3 Exercise `GET /api/interactions/actions` against the running stack and confirm the codes match what the logs hold
- [x] 7.4 Confirm no migration, no new permission key, and no change to the feed endpoint
