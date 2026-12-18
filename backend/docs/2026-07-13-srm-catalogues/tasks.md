## 1. Shared contract + moved catalogues

- [x] 1.1 Add `ICatalogue { string Code { get; } string DisplayName { get; } }` in SharedKernel (`Talim.Erp.SharedKernel.Catalogues`)
- [x] 1.2 Move `Country.cs` + `Language.cs` to `Talim.Erp.SharedKernel.Catalogues`; add a third ctor arg for the display label and a `DisplayName` property (`Code => Name`); implement `ICatalogue`; keep the existing members. Example: `new("AU", "Australia", 36)`
- [x] 1.3 Update all SRM references to the new `Country`/`Language` namespace (handler, validator, mappers, `AddressDto`, `PartnerProfile`, `Partner`, EF config, tests)

## 2. Display names on the SRM catalogues

- [x] 2.1 Add `DisplayName` + `ICatalogue` to `PartnerType`, `RiskLevel`, `ProgramArea`, `RedFlag`, `PartnerStatus`, `DueDiligenceStatus` (labels: `Ngo`→"NGO", `GovernmentAgency`→"Government Agency", `WaterSanitation`→"Water Sanitation", etc.)

## 3. Address.Country as an enum

- [x] 3.1 In `Address` (SharedKernel VO), change `Country` from `string` to `Country`; `Create(...)` takes a `Country` (guard non-null); update equality components
- [x] 3.2 Update SRM callers: `CreatePartnerCommandHandler` resolves `Country.FromName(request.AddressCountry)`; `AddressDto`/mappers carry the `Country`; the response still serialises the code
- [x] 3.3 EF: map the owned `Address.Country` with `HasConversion(c => c.Name, v => Country.FromName(v))`, column unchanged (`nvarchar(120)`). Confirm `dotnet ef migrations` reports no schema change (empty migration only if EF insists)

## 4. Catalogues endpoint

- [x] 4.1 Add a catalogue registry mapping keys (`country`, `language`, `programArea`, `redFlag`, `partnerType`, `riskLevel`, `partnerStatus`, `dueDiligenceStatus`) to each catalogue's `{ code, name }` list; include the shared Country/Language + the SRM ones
- [x] 4.2 Add `GET /api/srm/catalogues` endpoint (route constant), `Policies(PermissionPolicy.For(SrmPermissions.Access))`, returning `{ key: [{ code, name }] }` (optional `?keys=` filter)

## 5. Verification

- [x] 5.1 Backend builds — `dotnet build` clean
- [x] 5.2 No pending EF schema migration (the Address.Country converter is code-only)
- [x] 5.3 Existing partner/domain unit tests pass (namespace move + Address retype); add a catalogue/DisplayName sanity test
- [ ] 5.4 `GET /api/srm/catalogues` returns all catalogues with code+name; creating a partner with an out-of-catalogue address country is rejected (pending user)
