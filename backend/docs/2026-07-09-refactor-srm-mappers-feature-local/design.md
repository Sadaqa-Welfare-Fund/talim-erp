## Context

SRM's Partner mapping is split across two places that differ from the reference repo:

```
 sadaqa (Srm) now                              sadaqa (Assets) — the reference
 ───────────────                              ──────────────────────────────
 Application/Mappers/PartnerMapper            Application/Features/<F>/Mappers/<F>Mappers
   domain → DTO (VO/enum flatten)               DTO → Response only (internal static)
 Api/Endpoints/Partners/Mappers/                domain → DTO : inline in handlers
   PartnerResponseMapper                        request → command : inline in endpoints
   request → command + DTO → Response
```

Both repos are single-project modules (no per-layer csproj), so `Application` referencing `ApiContracts` is a convention, not a project boundary — sadaqa's feature mappers already do it. DTOs are module-level (`Application/DTOs`) in both. The Partner read seams today: domain→DTO flattens value objects (`EmailAddress?.Value`), SmartEnums (`.Name`), nested `Address`/`BankAccount`, and collections of SmartEnum→string; DTO→response is a 1:1 copy including nested `Address`/`BankAccount`.

The team has decided to standardize SRM on the sadaqa layout, and (per the user) to keep the value-object / SmartEnum conversions as static methods inside the feature mapper. The earlier Mapperly route (and the tech-lead PR comment that prompted it) is intentionally dropped.

## Goals / Non-Goals

**Goals:**
- One feature-local `internal static` mapper per feature at `Application/Features/<Feature>/Mappers`.
- The Partner feature mapper does domain→DTO and DTO→response, with the needed VO/SmartEnum/nested conversions as private static methods inside it.
- request→command built inline in the endpoint.
- Delete the old `Application/Mappers/PartnerMapper` and `Api/.../PartnerResponseMapper`.
- Behavior and Partner API contracts unchanged; feature-local mapper unit test added (sadaqa parity).

**Non-Goals:**
- Source-generated mapping (Mapperly) or any build-time completeness enforcement.
- Applying the layout to other aggregates (Contact, Project) — follow-up.
- Moving DTOs into feature folders (they stay module-level, as in sadaqa).
- Collapsing the DTO or the response type (both remain).

## Decisions

- **Feature-local `internal static` `PartnerMappers`** at `Application/Features/Partners/Mappers/PartnerMappers.cs`. Matches sadaqa's `AssetMappers`. *Alternative rejected:* keep the flat `Application/Mappers` — diverges from the reference for no benefit.
- **One class, both read transforms + conversions inside.** `ToDto`/`ToListItemDto` (domain→DTO) and `ToResponse`/`ToListItemResponse` (DTO→response) live together; private static helpers do VO→`.Value`, SmartEnum→`.Name`, `Address`→`AddressDto`/`AddressResponse`, `BankAccount`→`BankAccountDto`/`BankAccountResponse`. This satisfies the user's "conversion methods inside the mapper." *Note:* pure sadaqa keeps domain→DTO inline in handlers; we consolidate it into the mapper per the user's request.
- **request→command inline in the endpoint** (`CreatePartnerEndpoint`), deleting the Api-layer mapper — sadaqa convention.
- **`Application` → `ApiContracts` accepted.** The feature mapper builds responses, so it imports `ApiContracts` response types; single project, sadaqa-consistent. *Alternative rejected:* keep DTO→response in the Api layer — that is exactly the split we are removing.
- **Mapper unit test** `PartnerMappersTests` mirroring sadaqa's `*MappersTests` — round-trips domain→DTO→response asserting fields carry through. Part of the sadaqa pattern (its completeness safety net), not the tech-lead's source-gen suggestion.

## Risks / Trade-offs

- `Application` now depends on `ApiContracts` → accepted convention (sadaqa does it; single project). Mitigation: only the feature mapper imports the response types; handlers still return DTOs.
- Hand-written mapping keeps the silent-field-drop possibility the review flagged → mitigated by the mapper unit test, the sadaqa way (not by source-gen).
- Consolidating domain→DTO into the mapper (vs sadaqa's inline-in-handler) is a small, deliberate divergence from pure sadaqa → documented; keeps all Partner mapping in one file.

## Migration Plan

1. Create `Application/Features/Partners/Mappers/PartnerMappers.cs` with `ToDto`/`ToListItemDto`, `ToResponse`/`ToListItemResponse`, and private static conversion helpers (VO/SmartEnum/Address/BankAccount).
2. Point Partner query/command handlers at `PartnerMappers.ToDto`/`ToListItemDto`.
3. Inline request→command in `CreatePartnerEndpoint`; point Partner endpoints at `PartnerMappers.ToResponse`/`ToListItemResponse`.
4. Delete `Application/Mappers/PartnerMapper.cs` and `Api/Endpoints/Partners/Mappers/PartnerResponseMapper.cs`.
5. Add `PartnerMappersTests`.
6. Build clean + Partner test suite green (behavior unchanged).
7. Rollback: restore the two deleted files and revert the call sites; DTOs/contracts untouched, so the revert is local.

## Open Questions

- None blocking. Follow-up: apply the same layout to Contact/Project when they return.
