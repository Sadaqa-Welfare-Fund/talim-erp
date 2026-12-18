## Why

The Partner PR review surfaced four points worth acting on: the domain layer buckets types by technical kind (`Aggregates/`, `Enums/`, ...) which misfiles the `PartnerProfile` construction input and does not scale as more aggregates (Contact) arrive; the command→domain construction is built inline in the handler and will be duplicated by the upcoming Update flow; the partners list query tracks entities it never mutates; and the paging offset can overflow `int` and surface as a query-time `500` instead of a validation `400`.

## What Changes

- Reorganize the SRM Domain layer to **one folder per aggregate**: `Domain/Partners/` holding `Partner` and `PartnerProfile` at the slice root, with `Enums/`, `Events/`, `Specifications/`, `ValueObjects/` subfolders (`BankAccount` under `ValueObjects/`). Namespaces follow the folders (`Talim.Erp.Srm.Domain.Partners[.Enums|.Events|.Specifications|.ValueObjects]`). `PartnerProfile` stops living beside the aggregate as if it were one — it is a construction input (parameter object).
- Document the folder-per-aggregate convention in `backend/AGENTS.md` so the future Contact aggregate follows the same layout.
- Extract the `CreatePartnerCommand → PartnerProfile` construction (including the `Resolve`/`ResolveList` SmartEnum resolution) into `PartnerMappers` as a write-side transform, so the handler stays thin and the upcoming Update flow reuses one mapping.
- Add `AsNoTracking` to the partners list specification (read-only projection).
- Reject out-of-range page requests with `400` before the offset can overflow `int`, instead of failing at query time with `500`.

## Capabilities

### New Capabilities
- `domain-aggregate-layout`: each SRM domain aggregate lives in its own `Domain/<Aggregate>/` folder (with `Enums/`, `Events/`, `Specifications/` subfolders and namespaces following the folders); construction-input parameter objects live with their aggregate but are not treated as aggregates.

### Modified Capabilities
- `object-mapping`: the feature mapper additionally builds the command→domain-construction-input (`PartnerProfile`) and owns the SmartEnum `FromName` resolution it needs; the request→command mapping stays inline in the endpoint (unchanged).
- `partner-management`: the list endpoint rejects a page range too large to compute a valid offset with a `400` validation error rather than surfacing a server error.

## Impact

- **Domain (moved):** `Partner`, `PartnerProfile` (slice root), `BankAccount` (`ValueObjects/`), all SRM SmartEnums (`Enums/`), `PartnerCreatedDomainEvent` (`Events/`), `PartnersListSpecification` (`Specifications/`) — new folders + namespaces.
- **Rippled `using`/refs (~16 src):** Application (handlers, validators, `PartnerMappers`, DTOs), Infrastructure (`PartnerConfiguration`, `SrmDbContext`, `PartnerRepository`, `IPartnerRepository`).
- **Tests (3):** `CreatePartnerCommandHandlerTests`, `PartnerQueryHandlerTests`, `PartnerMappersTests` (usings); `ArchitectureRulesTests.cs` typeof anchor for the Partner assembly.
- **EF:** regenerate `SrmDbContextModelSnapshot.cs` to match new type namespaces — no schema change, no new migration. Historical migration `Designer.cs` left as-is.
- **Behavior:** list query no longer tracks; out-of-range page → `400` instead of `500`. No API contract change.
- **Docs:** `backend/AGENTS.md` gains the folder-per-aggregate convention.
- **Out of scope:** applying the layout to a Contact aggregate (does not exist yet — the convention guides that future work).
