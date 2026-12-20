## 1. DTO ref type

- [x] 1.1 Add `CatalogueRefDto(string Code, string Name)` in `Application/DTOs` (carries code + display name through the DTO layer without leaking domain enums)

## 2. Response + DTO retype

- [x] 2.1 In `PartnerResponse` (ApiContracts): retype `PartnerType`, `Status`, `RiskLevel`, `DueDiligenceStatus` to `CatalogueItemResponse?`/`CatalogueItemResponse`, and `Countries`/`Languages`/`ProgramAreas`/`RecommendedFor`/`CautionFor`/`AvoidFor`/`RedFlags` to `IReadOnlyCollection<CatalogueItemResponse>`; retype `AddressResponse.Country` to `CatalogueItemResponse`. Leave `BankAccountResponse.Currency` a string
- [x] 2.2 In `PartnerListItemResponse`: retype `PartnerType`/`Status`/`RiskLevel` to `CatalogueItemResponse?`/`CatalogueItemResponse`
- [x] 2.3 In `PartnerDto`/`PartnerListItemDto`/`AddressDto`: mirror the retype using `CatalogueRefDto`

## 3. Mapper

- [x] 3.1 Add helpers `Ref(ICatalogue) => new CatalogueRefDto(c.Code, c.DisplayName)` and `Refs(IEnumerable<ICatalogue>)` in `PartnerMappers`
- [x] 3.2 `ToDto`/`ToListItemDto`: project each catalogue field through `Ref`/`Refs` (null-propagating for optional `partnerType`/`riskLevel`); `address.Country` via `Ref`
- [x] 3.3 `ToResponse`/`ToListItemResponse`/`ToAddressResponse`: map `CatalogueRefDto` → `CatalogueItemResponse`

## 4. Verification

- [x] 4.1 Backend builds — `dotnet build` clean
- [x] 4.2 Update + run unit tests (mapper/query tests assert the `{ code, name }` shape); all green
- [ ] 4.3 `GET /api/partners/{id}` returns catalogue fields as `{ code, name }` (incl. `address.country`), currency still a string; list items expanded too (pending user)
