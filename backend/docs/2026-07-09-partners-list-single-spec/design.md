## Context

The partners list uses two specifications with an identical filter:
- `PartnersListSpecification(search, status, pageNumber, pageSize)` — `Where` (search + status) + `OrderBy(Name)` + `Skip`/`Take`; used by `ListAsync` for the page.
- `PartnersListFilterSpecification(search, status)` — the same `Where` block, no paging; used by `CountAsync` for the total.

The two `Where` blocks are byte-for-byte identical and must be kept in sync.

`EfRepository<TContext, TAggregate>` extends Ardalis `RepositoryBase<T>` and only overrides `SaveChangesAsync`; `CountAsync` is the inherited Ardalis implementation, which applies the specification **criteria-only** — the `Where` evaluators run, paging/ordering/includes are skipped. So `CountAsync(pagedSpec)` already returns the unpaged, filter-accurate total.

Reference repo comparison: `../sadaqa_erp` has the same List/Filter split and **also duplicates the filter byte-for-byte** (`AssetsListSpecification` vs `AssetsListFilterSpecification`), so it is not a model to mirror here — this improves on it.

## Goals / Non-Goals

**Goals:**
- One specification for both the page and the count, so the filter cannot drift (same object).
- No behaviour change: same page, same filter-accurate total.

**Non-Goals:**
- Changing the list contract, ordering, or paging semantics.
- Refactoring `Contact`'s list/filter pair (follow-up).
- A shared `ApplyFilter` extension or inheritance between two specs — unnecessary once the second spec is removed.

## Decisions

- **Single spec, delete the filter spec.** `ListPartnersQueryHandler` passes one `PartnersListSpecification` to both `_repository.ListAsync(spec)` (page) and `_repository.CountAsync(spec)` (total). Ardalis `CountAsync` is criteria-only, so it counts the filtered set ignoring `Skip`/`Take`/`OrderBy`. The count and page filters are identical *by construction* — the same object. *Alternatives rejected:* the reviewer's `ApplyFilter` extension or `PartnersListSpecification : PartnersListFilterSpecification` — both keep two specs; removing the second one is strictly simpler and equally provable.
- **Verify the criteria-only behaviour with a test.** Because the whole change rests on `CountAsync` ignoring paging, add a repository/integration test asserting `CountAsync(pagedSpec)` returns the full filtered count with a page smaller than the result set. If a future Ardalis change altered this, the test fails loudly.

## Risks / Trade-offs

- The change hinges on Ardalis `CountAsync` being criteria-only → true for Ardalis.Specification 9.3.1 and long-standing; pinned by the new test.
- Someone later reading the handler might expect a separate count spec → a short comment on the `CountAsync(spec)` call documents that Ardalis counts criteria-only.

## Migration Plan

1. Delete `Domain/Specifications/PartnersListFilterSpecification.cs`.
2. `ListPartnersQueryHandler`: build one `PartnersListSpecification`; call `ListAsync(spec)` then `CountAsync(spec)`; drop the second spec; add the clarifying comment.
3. Add a test proving `CountAsync(pagedSpec)` returns the unpaged total (unit against a fake/repository, or an integration test).
4. Build clean + Partner suites green.
5. Rollback: reinstate the filter spec and the two-spec handler — local, no contract change.

## Open Questions

- Whether the count-behaviour test belongs in the application unit tests (mocked repo can't prove Ardalis behaviour) or the integration tests (real EF, proves it) — prefer the integration test since it exercises the actual `CountAsync`.
