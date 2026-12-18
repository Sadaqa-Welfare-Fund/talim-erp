## 1. Declare each length once, on the aggregate

Each constant takes the value the column already carries, so the EF model does not move. Files under
`backend/Services/Talim.Erp.Srm/Domain/Catalogues/`.

- [x] 1.1 `CampaignTypes/Aggregates/CampaignType.cs` — `public const int MaxNameLength = 200;`
- [x] 1.2 `Countries/Aggregates/Country.cs` — `MaxNameLength = 120`
- [x] 1.3 `Currencies/Aggregates/Currency.cs` — `MaxNameLength = 100`
- [x] 1.4 `Languages/Aggregates/Language.cs` — `MaxNameLength = 120`
- [x] 1.5 `PartnerTypes/Aggregates/PartnerType.cs` — `MaxNameLength = 120`
- [x] 1.6 `ProgramAreas/Aggregates/ProgramArea.cs` — `MaxNameLength = 120` and
      `MaxDescriptionLength = 1000`
- [x] 1.7 `ProjectTypes/Aggregates/ProjectType.cs` — `MaxNameLength = 200`
- [x] 1.8 `RedFlags/Aggregates/RedFlag.cs` — `MaxNameLength = 120`
- [x] 1.9 Place and document each constant the way `ProjectActivityLog.MaxDescriptionLength` does, so
      the catalogues visibly rejoin the existing convention rather than inventing a parallel one

## 2. Point persistence and validation at the declaration

All eight configurations under `Infrastructure/Persistence/Configurations/`, all sixteen validators
under `Application/Features/Catalogues/*/Commands/{Create,Update}*/`.

- [x] 2.1 Replace the numeric literal in the eight `*Configuration.cs` name mappings with the
      aggregate constant, including `ProgramAreaConfiguration`'s description
- [x] 2.2 Replace the literal in the eight `Create*CommandValidator.cs` files with the same constant
- [x] 2.3 Replace the literal in the eight `Update*CommandValidator.cs` files with the same constant
- [x] 2.4 Confirm the two country validators are now 120 — this is the reported bug and the only
      behaviour change in the whole change

## 3. Clear the copy-paste trail

- [x] 3.1 `Countries/Commands/CreateCountries/CreateCountriesCommandValidator.cs` — `"Campaign type
      name is required."` → country wording, `"Campaign type code is required."` → country wording
- [x] 3.2 `ProjectTypes/Commands/CreateProjectTypes/CreateProjectTypesCommandValidator.cs` —
      `"Campaign type name is required."` → project-type wording
- [x] 3.3 `Domain/Catalogues/Countries/Aggregates/Country.cs` — rewrite the summary: it currently
      describes a campaign type ("classifying a campaign (Fundraising, Awareness, Emergency
      Relief …)") and contains a `that … that` fragment left by a find/replace
- [x] 3.4 `Shared/Talim.Erp.ApiContracts/Srm/Requests/CountryRequests.cs` — doc comment says "a code
      that collides with a different type"; it means a different country
- [x] 3.5 Rename `CreateCountriesCommand.Types` to `Countries`, updating
      `CreateCountriesCommandHandler.cs:18`, `CreateCountriesCommandValidator.cs:9,11` and
      `Api/Endpoints/Catalogues/Countries/CreateCountriesEndpoint.cs:31`; confirm
      `CreateCountriesRequest` is untouched so the JSON payload is unchanged
- [x] 3.6 Sweep the catalogue features for any remaining sibling-catalogue wording — grep the
      validators and aggregates for a catalogue name that does not match the folder it sits in

## 4. Verify

- [x] 4.1 `dotnet build` the backend solution — the rename is a compile-time gate, and no new
      warnings should appear
- [x] 4.2 Grep the eight configurations and sixteen validators for a remaining numeric literal on a
      catalogue name or description; a half-applied sweep must be visible rather than plausible
- [x] 4.3 Confirm no migration is needed — run the EF pending-model-changes check against the SRM
      context and expect no model diff, since every constant equals its column's existing value
- [x] 4.4 Add validator tests beside the existing ones in
      `tests/Talim.Erp.Srm.Application.UnitTests/`: a 120-character country name is accepted and a
      121-character one is rejected, asserted against both `CreateCountriesCommandValidator` and
      `UpdateCountryCommandValidator`
- [x] 4.5 Verify the new test fails against the pre-change 200 — a boundary test that has never been
      seen red does not prove the boundary moved
- [x] 4.6 `dotnet test` the SRM projects (`Srm.Application.UnitTests`, `Srm.Domain.UnitTests`,
      `Srm.Infrastructure.IntegrationTests`) and `Architecture.Tests`
- [x] 4.7 `openspec validate align-catalogue-name-lengths --strict`

## 5. Close the loop

- [ ] 5.1 Reply on the PR thread: confirm the mismatch, state that both country validators carried
      the 200 rather than only the create one, that CampaignType and ProjectType were checked and
      match their own columns, and that the number now lives once on the aggregate following the
      `ProjectActivityLog.MaxDescriptionLength` precedent
- [ ] 5.2 Raise the deferred concern as its own change: the backend registers no global exception
      handler, so any unmapped infrastructure exception reaches the client as a bare 500 — the same
      concern as the `ToProblem`/`ResultStatus` follow-up left over from
      `fix-catalogue-update-notfound`
- [ ] 5.3 Run `/opsx:archive align-catalogue-name-lengths` once the PR thread is resolved
