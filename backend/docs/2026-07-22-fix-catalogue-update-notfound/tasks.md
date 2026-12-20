## 1. Map NotFound on the catalogue update endpoints

Each task adds one arm, `ResultStatus.NotFound => result.ToProblem(StatusCodes.Status404NotFound),`,
placed directly after the `Ok` arm to match the ordering in the sibling `Get*Endpoint` file. All
paths are under `backend/Services/Talim.Erp.Srm/Api/Endpoints/Catalogues/`.

- [x] 1.1 `Countries/UpdateCountryEndpoint.cs` — add the arm; confirm `Microsoft.AspNetCore.Http` is
      already imported for `StatusCodes`
- [x] 1.2 `Currencies/UpdateCurrencyEndpoint.cs` — add the arm
- [x] 1.3 `Languages/UpdateLanguageEndpoint.cs` — add the arm
- [x] 1.4 `ProgramAreas/UpdateProgramAreaEndpoint.cs` — add the arm
- [x] 1.5 `PartnerTypes/UpdatePartnerTypeEndpoint.cs` — add the arm
- [x] 1.6 `ProjectTypes/UpdateProjectTypeEndpoint.cs` — add the arm
- [x] 1.7 `CampaignTypes/UpdateCampaignTypeEndpoint.cs` — add the arm
- [x] 1.8 `RedFlags/UpdateRedFlagEndpoint.cs` — add the arm
- [x] 1.9 Re-run the sweep that found the gap and confirm every
      `Api/Endpoints/Catalogues/*/Update*Endpoint.cs` now contains `ResultStatus.NotFound` exactly
      once, and that no other arm was disturbed

## 2. Guard the pattern with a fitness test

- [x] 2.1 Add `CatalogueEndpointResultMappingTests.cs` to `tests/Talim.Erp.Architecture.Tests/`,
      following the existing file's summary-comment convention (state which rule it encodes and why)
- [x] 2.2 Implement repo-root discovery by walking up from `AppContext.BaseDirectory` until the
      directory containing `backend/Services/Talim.Erp.Srm` is found; fail the test with a clear
      message if it is not, so the test cannot silently pass on zero files
- [x] 2.3 Assert the discovered set of id-addressed catalogue endpoint files is non-empty before
      asserting anything about their contents — a scan that finds nothing must fail, not pass
- [x] 2.4 Assert every `Api/Endpoints/Catalogues/**/{Get,Update}*Endpoint.cs` contains
      `ResultStatus.NotFound`, reporting all offending file names in one failure message rather than
      stopping at the first
- [x] 2.5 Verify the test fails when the arm is removed from one endpoint, then restore the arm —
      a guard that has never been seen red is not known to work

## 3. Verify

- [x] 3.1 `dotnet build` the backend solution and confirm no new warnings from the edited files
- [x] 3.2 `dotnet test tests/Talim.Erp.Architecture.Tests` — new test green
- [x] 3.3 `dotnet test` across the SRM test projects (`Srm.Application.UnitTests`,
      `Srm.Domain.UnitTests`, `Srm.Infrastructure.IntegrationTests`) to confirm nothing regressed
- [x] 3.4 `openspec validate fix-catalogue-update-notfound --strict`

## 4. Close the loop

- [ ] 4.1 Reply on the PR thread: confirm the finding, note the scope was 8 endpoints rather than the
      4 listed (Languages, ProgramAreas, PartnerTypes and RedFlags had the same gap), and name the
      fitness test that prevents recurrence
- [ ] 4.2 Raise the deferred follow-up as its own change — make the parameterless
      `ArdalisResultHttpExtensions.ToProblem` map `ResultStatus` instead of assuming 500 — after
      sweeping ApiGateway and Notifications callers for anything relying on the current default
- [ ] 4.3 Run `/opsx:archive fix-catalogue-update-notfound` once the PR thread is resolved
