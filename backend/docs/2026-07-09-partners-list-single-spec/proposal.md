## Why

`PartnersListFilterSpecification` (used for the count) and `PartnersListSpecification` (used for the page) carry a byte-for-byte identical search + status filter that must be edited together and can drift. Ardalis `CountAsync` evaluates a specification **criteria-only** (it applies the `Where` clauses and ignores `Skip`/`Take`/`OrderBy`), so a single spec can serve both queries — the count and the page filter are then provably identical because they are the same object.

## What Changes

- Delete `PartnersListFilterSpecification`.
- `ListPartnersQueryHandler` uses one `PartnersListSpecification(search, status, pageNumber, pageSize)` for both `ListAsync` (page) and `CountAsync` (total) — `CountAsync` ignores the paging/ordering and counts only the filtered set.
- No API/behaviour change: the same page and the same total are returned.

## Capabilities

### Modified Capabilities
- `partner-management`: the "List partners" requirement's paging is now backed by a single specification (count = same filter, no separate filter spec). Behaviour is unchanged — still a paged result with a filter-accurate total.

## Impact

- **Module `Talim.Erp.Srm`**: remove `Domain/Specifications/PartnersListFilterSpecification.cs`; `ListPartnersQueryHandler` passes one spec to `ListAsync` and `CountAsync`.
- **Repository**: relies on the inherited Ardalis `RepositoryBase.CountAsync` (criteria-only) — `EfRepository` does not override it.
- **Tests**: add a test proving `CountAsync(pagedSpec)` returns the unpaged total (e.g. 5 rows, pageSize 2 → count 5); existing list-handler tests stay green.
- **Follow-up (out of scope)**: `Contact` has the same List/Filter spec pair — apply the same single-spec treatment when touched.
