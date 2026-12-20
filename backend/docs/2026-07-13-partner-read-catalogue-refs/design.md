## Context

`PartnerMappers` projects the aggregate → `PartnerDto` (SmartEnums flattened to `.Name` = code) → `PartnerResponse`. Every catalogue field is currently a `string` code (or `IReadOnlyCollection<string>`). `srm-catalogues` added `DisplayName` to every catalogue (via `ICatalogue`) and a `CatalogueItemResponse(Code, Name)` DTO, but the partner reads still emit codes only. `address.Country` is now the `Country` enum. The write side (create/update) takes codes and is out of scope.

## Goals / Non-Goals

**Goals:**
- Partner read responses (get-by-id + list) carry `{ code, name }` for every catalogue field, so consult screens need no catalogue fetch.
- One uniform shape (`CatalogueItemResponse`) for all catalogue fields, single and list.
- No database change; the write contract unchanged.

**Non-Goals:**
- Changing the request/write shape (still codes).
- Frontend adaptation; other modules' reads.

## Decisions

**Uniform `{ code, name }` object for every catalogue field — reuse `CatalogueItemResponse`.**
Single-valued fields (`partnerType`, `status`, `riskLevel`, `dueDiligenceStatus`, `address.country`) become one `CatalogueItemResponse` (nullable where the value is optional); list fields become `IReadOnlyCollection<CatalogueItemResponse>`. Chosen over parallel `*Name` fields (awkward for arrays — two index-coupled lists) and over leaving arrays as codes (inconsistent with the stated goal). Currency stays a `string` (it is a free value, not a catalogue).

**Carry code+name through the DTO with a `CatalogueRefDto`.**
`ToDto` flattens enums today, discarding `DisplayName`. Add `CatalogueRefDto(string Code, string Name)` in the application DTOs; `ToDto` projects each `ICatalogue` to it (`Code => Name`, `Name => DisplayName`); `ToResponse` maps `CatalogueRefDto` → `CatalogueItemResponse`. Keeps the layer boundary (DTOs don't leak domain enums) while preserving the label.

**Mapper helpers.**
`Ref(ICatalogue c) => new CatalogueRefDto(c.Code, c.DisplayName)` and a list variant `Refs(IEnumerable<ICatalogue>)`. `ToDto` uses them for the single fields (null-propagating for optional ones) and the arrays; `address.Country` maps through `Ref`.

**Reads only; write unchanged; no DB.**
Create/update requests keep sending codes; the aggregate and persistence are untouched. This is purely a read-projection change.

## Risks / Trade-offs

- **Breaking read shape** → every catalogue field's JSON changes (scalar string → object, string[] → object[]). Frontend read types must follow; tracked as a separate frontend change. Intentional per the decision.
- **Supersedes `srm-catalogues`'s code-only reads** → both are active; the main spec is reconciled at archive so it doesn't hold contradictory scenarios.
- **List payload grows** → list items now carry objects for type/status/risk instead of short codes; negligible for a paged list, and it saves a catalogue round-trip on the listing screen.
- **Currency stays a string** → correct (not a catalogue); a reader must not expect a `{code,name}` there.
