## Why

The SRM module organizes mapping differently from the reference repo (`../sadaqa_erp`): a flat module-level `Application/Mappers` for domain→DTO plus a separate `Api/Endpoints/.../Mappers` for DTO→response. sadaqa co-locates the mapper with its feature (`Application/Features/<Feature>/Mappers`) as an `internal static` class. We are standardizing SRM on the sadaqa layout for consistency and vertical-slice cohesion, and consolidating the value-object / SmartEnum conversions as static methods inside the feature mapper.

## What Changes

- Move Partner mapping into a single feature-local `internal static` mapper: `Application/Features/Partners/Mappers/PartnerMappers.cs` (sadaqa layout).
- The feature mapper holds both read transforms — `ToDto`/`ToListItemDto` (domain→DTO) and `ToResponse`/`ToListItemResponse` (DTO→response) — plus the **static conversion methods it needs** (value object → `.Value`, SmartEnum → `.Name`, nested `Address`/`BankAccount`) as private statics inside the class.
- Move request→command construction inline into the endpoint (`CreatePartnerEndpoint`), the sadaqa convention, and delete the Api-layer `PartnerResponseMapper`.
- Delete the old module-level `Application/Mappers/PartnerMapper.cs`.
- `Application` referencing `ApiContracts` (so the feature mapper can build responses) is accepted as the standard — the module is a single project and sadaqa does the same.
- Add a feature-local mapper unit test mirroring sadaqa's `*MappersTests` (round-trips the transforms), completing the sadaqa pattern.
- DTOs stay module-level in `Application/DTOs` (unchanged — sadaqa keeps them there too).

Not breaking: the Partner API request/response contracts and behavior are unchanged. This is an internal reorganization; the tech-lead PR comment about source-generated mappers is intentionally not pursued.

## Capabilities

### New Capabilities
- `object-mapping`: the SRM mapping convention — a feature-local `internal static` mapper per feature that performs domain→DTO and DTO→response, with value-object / SmartEnum conversions as static methods inside it, and request→command built inline in the endpoint.

### Modified Capabilities
<!-- None. Partner request/response contracts and behavior are unchanged. -->

## Impact

- **Module `Talim.Erp.Srm`**: new `Application/Features/Partners/Mappers/PartnerMappers.cs`; removed `Application/Mappers/PartnerMapper.cs` and `Api/Endpoints/Partners/Mappers/PartnerResponseMapper.cs`.
- **Call sites**: Partner query/command handlers call `PartnerMappers.ToDto(...)`; Partner endpoints call `PartnerMappers.ToResponse(...)` and build the command inline.
- **Dependencies**: no new packages (no Mapperly). `Application` folder now references `ApiContracts` types (same project).
- **Tests**: existing Partner handler/endpoint tests stay green; new `PartnerMappersTests` verifies the transforms.
- **Follow-up (out of scope)**: apply the same feature-local layout to future aggregates (Contact, Project).
