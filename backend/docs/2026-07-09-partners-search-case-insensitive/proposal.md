## Why

The partners list search uses `p.Name.Contains(term)`, which EF Core translates to a `LIKE` that is case-sensitive under Postgres' default collation — so searching "acme" does not match "Acme". Users expect a name search to be case-insensitive.

## What Changes

- In `PartnersListSpecification`, lower-case both sides: `var term = search.Trim().ToLower();` and `p.Name.ToLower().Contains(term)`, translating to a case-insensitive `LOWER(name) LIKE '%term%'`.
- Strengthen the existing list integration test to assert case-insensitivity (search "acme" matches seeded "Acme").

Deliberately **not** using `EF.Functions.ILike`: the specification lives in the `Domain` layer, and the architecture fitness test `Domain_layer_has_no_infrastructure_dependencies` forbids Domain from depending on `Microsoft.EntityFrameworkCore` / `Npgsql`. `EF.Functions.ILike` would pull those into Domain and fail that test. `ToLower().Contains(...)` uses only BCL string methods, keeps EF Core's automatic `%`/`_` wildcard escaping, and matches the reference repo (`../sadaqa_erp` uses `value.ToLower().Contains(search)`).

## Capabilities

### Modified Capabilities
- `partner-management`: the "List partners" search filter is case-insensitive.

## Impact

- **Module `Talim.Erp.Srm`**: one line in `Domain/Specifications/PartnersListSpecification.cs` (the only remaining list spec — the filter spec was removed earlier, so this is a single-site fix).
- **Tests**: the `PartnersListSpecificationTests` integration test seeds a mixed-case name and searches with a different case to prove the match.
- **No API change**: the request/response shape is unchanged; only the match semantics broaden.
- **Follow-up (out of scope)**: for large datasets, a functional index on `LOWER(name)` (or `pg_trgm`) would let the case-insensitive search use an index; negligible at current scale.
