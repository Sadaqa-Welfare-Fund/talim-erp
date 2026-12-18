## 1. Feature-local mapper

- [x] 1.1 Create `Application/Features/Partners/Mappers/PartnerMappers.cs` (`internal static`) with `ToDto`/`ToListItemDto` (domain→DTO) and `ToResponse`/`ToListItemResponse` (DTO→response)
- [x] 1.2 Add the private static conversion helpers inside the class: value object → `.Value`, SmartEnum → `.Name` (single + collection), nested `Address`→`AddressDto`/`AddressResponse`, `BankAccount`→`BankAccountDto`/`BankAccountResponse`

## 2. Rewire call sites

- [x] 2.1 Point Partner query/command handlers at `PartnerMappers.ToDto` / `ToListItemDto`
- [x] 2.2 Inline request→command construction in `CreatePartnerEndpoint`
- [x] 2.3 Point Partner endpoints (get/list) at `PartnerMappers.ToResponse` / `ToListItemResponse`

## 3. Remove old mappers

- [x] 3.1 Delete `Application/Mappers/PartnerMapper.cs` (and the now-empty `Application/Mappers` folder)
- [x] 3.2 Delete `Api/Endpoints/Partners/Mappers/PartnerResponseMapper.cs`

## 4. Tests + verification

- [x] 4.1 Add `PartnerMappersTests` (Application unit tests) mirroring sadaqa's `*MappersTests`: round-trip domain→DTO→response asserting fields carry through, including nested `Address`/`BankAccount` and SmartEnum/VO flattening
- [x] 4.2 `dotnet build` the solution clean (0 warnings)
- [x] 4.3 Partner test suite green (domain + application + architecture), confirming behavior unchanged
- [x] 4.4 `openspec validate refactor-srm-mappers-feature-local` without errors
