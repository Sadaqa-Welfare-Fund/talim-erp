## Context

`PartnersListSpecification` filters by name with `p.Name.Contains(term)`. EF Core translates `string.Contains` to a `LIKE '%term%'`, which under Postgres' default (deterministic) collation is case-sensitive — "acme" won't match "Acme". This is the only list spec left (the filter spec was removed in the single-spec change), so the fix is one site.

`Talim.Erp.Srm.Domain` does not depend on EF Core, and the architecture fitness test `Domain_layer_has_no_infrastructure_dependencies` enforces that (`InfrastructureDependencies` includes `Microsoft.EntityFrameworkCore` and `Npgsql`). The reference repo does case-insensitive search with `value.ToLower().Contains(searchTerm.Trim().ToLower())`.

## Goals / Non-Goals

**Goals:**
- Case-insensitive name search.
- No new Domain dependency; arch tests stay green.
- Prove it with the existing integration test.

**Non-Goals:**
- `EF.Functions.ILike` (adds an EF/Npgsql dependency to Domain — forbidden by the arch test).
- Adding a functional/trigram index (future perf work; not needed at current scale).
- Changing status filtering or paging.

## Decisions

- **`ToLower().Contains(...)` on both sides.** `var term = search.Trim().ToLower();` then `Query.Where(p => p.Name.ToLower().Contains(term))`. Translates to `LOWER(name) LIKE '%term%'` — case-insensitive. *Alternative rejected:* `EF.Functions.ILike(p.Name, $"%{term}%")` — Postgres-native and index-friendlier, but it lives in `Microsoft.EntityFrameworkCore`/`Npgsql`, so using it in the Domain spec breaks `Domain_layer_has_no_infrastructure_dependencies`; it also needs manual `%`/`_` escaping. `ToLower().Contains` keeps EF Core's automatic wildcard escaping and matches sadaqa.
- **Keep it in the Domain spec.** The spec stays pure BCL; no layering change.

## Risks / Trade-offs

- `LOWER(name)` can't use a plain index on `Name` → acceptable at current scale; a functional index on `LOWER(name)` or `pg_trgm` is the future fix if search gets slow. Documented, not done now.
- Behaviour broadens (more rows match) — intended; captured in the spec's case-insensitive scenario.

## Migration Plan

1. `PartnersListSpecification`: lower-case the term and the column in the `Where`.
2. Extend `PartnersListSpecificationTests`: seed a mixed-case name (e.g. "Acme 1"…"Acme 5") and search with a different case (`"acme"`) to assert the matches and the count.
3. Build clean + Partner suites green (incl. the arch test, which must still pass — proving no EF leaked into Domain).
4. Rollback: revert the single line; local, no contract change.

## Open Questions

- None. Future: functional/trigram index if the case-insensitive scan becomes a hotspot.
