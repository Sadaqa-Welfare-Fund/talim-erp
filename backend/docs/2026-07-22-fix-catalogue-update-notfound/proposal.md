## Why

Every catalogue `Update` endpoint returns HTTP 500 when the id does not exist. The command handlers
correctly return `Result.NotFound()`, but the endpoints' status switch has no `ResultStatus.NotFound`
arm, so the result falls through to `_ => result.ToProblem()`, whose parameterless overload is
hardcoded to `Status500InternalServerError`. Eight capability specs already require a not-found
response for this case, so the API contract is currently violated on every catalogue update route.
This was raised in PR review on `feat/campaign-module` and blocks the merge.

## What Changes

- Add `ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound)` to the status switch
  of all eight catalogue `Update` endpoints: Countries, Currencies, Languages, ProgramAreas,
  PartnerTypes, ProjectTypes, CampaignTypes, RedFlags.
- Match the arm ordering and formatting already used by the sibling `Get*Endpoint` files so the
  catalogue endpoints read as one consistent pattern.
- Add a fitness test in `Talim.Erp.Architecture.Tests` asserting every id-addressed catalogue
  endpoint carries the `NotFound` arm, so a ninth catalogue copied from the same skeleton fails a
  test instead of shipping the bug again. SRM has no HTTP endpoint test project, and standing one up
  is out of scope here.

Not in scope, deliberately deferred to a separate change: making the parameterless
`ArdalisResultHttpExtensions.ToProblem` map `ResultStatus` to its conventional HTTP code instead of
assuming 500. That is a shared-library behaviour change affecting ApiGateway and Notifications and
must not ride along with an endpoint bug fix.

## Capabilities

### New Capabilities

None. This change corrects implementation to match specs that already exist.

### Modified Capabilities

None. `country-catalogue`, `currency-catalogue`, `language-catalogue`, `program-area-catalogue`,
`partner-type-catalogue`, `project-type-catalogue`, `campaign-type-catalogue` and `red-flag-catalogue`
each already carry an update-of-unknown-id scenario requiring a not-found result. No requirement text
changes.

## Impact

- `backend/Services/Talim.Erp.Srm/Api/Endpoints/Catalogues/*/Update*Endpoint.cs` — eight files, one
  added switch arm each.
- API behaviour: `PUT` on any catalogue route with an unknown id changes from `500 Internal Server
  Error` to `404 Not Found`. Clients treating 500 as retryable will stop retrying a request that can
  never succeed. No response shape change; both statuses already return RFC7807 `ProblemDetails`.
- No handler, domain, persistence, migration, or contract changes.
- Shared `Talim.Erp.Web` is untouched, so ApiGateway and Notifications are unaffected.
