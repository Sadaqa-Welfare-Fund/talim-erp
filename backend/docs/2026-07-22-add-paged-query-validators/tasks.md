## 1. Confirm the gap before closing it

- [x] 1.1 Verify the five unguarded paged queries have no validator file:
  `ListProjectsQuery`, `ListPartnerActivityQuery`, `ListProjectActivityQuery`, `ListContactActivityQuery`,
  `ListCampaignActivityQuery`
- [x] 1.2 Read `ListPartnersQueryValidator` as the reference implementation — the three existing validators
  are identical apart from the query type name, and the new five must match them exactly
- [x] 1.3 Confirm all eight paged queries return `IRequest<Result<PaginationResult<T>>>`, so the discovery
  in group 2 finds every one of them and nothing else

## 2. Conformance test first, so it fails before it passes

- [x] 2.1 Add a parameterised paging-bounds test to
  `Talim.Erp.Architecture.Tests/ArchitectureRulesTests.cs` that discovers paged query types by reflecting
  over the SRM application assembly for types closing `IRequest<Result<PaginationResult<T>>>`
- [x] 2.2 Assert the discovery found the expected number of paged query types, so a reflection change that
  matches nothing fails loudly instead of silently passing with an empty set
- [x] 2.3 For each discovered type, resolve `IValidator<T>` from the container — a type with no registered
  validator fails here, which is what replaces a separate existence check
- [x] 2.4 For each discovered type, assert every out-of-bounds case is rejected: `pageSize` above `100`,
  `pageSize` of `0`, negative `pageSize`, `pageNumber` below `1`, and an overflowing `pageNumber`/`pageSize`
  combination
- [x] 2.5 For each discovered type, assert an in-bounds combination is accepted and that the defaults
  (page `1`, size `20`) are not rejected
- [x] 2.6 Run it and confirm it fails naming exactly the five types from 1.1, while the three already-guarded
  queries pass — this proves both the discovery and the assertions work before any validator makes it green

## 3. The five validators

- [x] 3.1 Add `ListProjectsQueryValidator` in
  `Application/Features/Projects/Queries/ListProjects/`
- [x] 3.2 Add `ListPartnerActivityQueryValidator` in
  `Application/Features/Partners/Queries/ListPartnerActivity/`
- [x] 3.3 Add `ListProjectActivityQueryValidator` in
  `Application/Features/Projects/Queries/ListProjectActivity/`
- [x] 3.4 Add `ListContactActivityQueryValidator` in
  `Application/Features/Contacts/Queries/ListContactActivity/`
- [x] 3.5 Add `ListCampaignActivityQueryValidator` in
  `Application/Features/Campaigns/Queries/ListCampaignActivity/`
- [x] 3.6 Each enforces `PageNumber >= 1`, `PageSize` in `1..100`, and the int32 offset-overflow rule
  computed in `long`, carrying the same explanatory comment as the existing three
- [x] 3.7 Re-run the conformance test from 2.6 and confirm all eight paged queries now pass

## 4. End-to-end behavior through the pipeline

- [x] 4.1 Assert that an out-of-bounds paged request fails at the pipeline, not only at the validator —
  covering one list read and one activity read, so the `ValidationBehavior` path itself is exercised
- [x] 4.2 Assert the rejection surfaces as a validation problem naming the offending field, rather than a
  500 or an empty page
- [x] 4.3 Assert an in-bounds request still returns its page with the same items, ordering and total count
  as before

## 5. Verify

- [x] 5.1 Confirm no handler, specification, endpoint, DI registration, or existing validator was modified —
  the diff is five validators, the conformance and pipeline tests, and the group 6 deletions
- [x] 5.2 Run the full test suite
- [ ] 5.3 Exercise `GET /api/projects?pageSize=1000` and each of the four activity endpoints with the same,
  confirming a 400 with the field named rather than a large page
- [ ] 5.4 Exercise `GET /api/projects?pageSize=0` and `?pageNumber=0`, confirming a 400 rather than an empty
  page
- [ ] 5.5 Exercise each of the five endpoints with valid paging, confirming unchanged responses
- [ ] 5.6 Exercise `GET /api/partners`, `/api/contacts` and `/api/campaigns` with valid paging, confirming
  the three already-guarded lists are unaffected

## 6. Remove the dead paging subsystem

Per D5. Deletion only — nothing is adopted, because clamping and rejecting are different contracts and
D4 chose rejection.

- [x] 6.1 Re-confirm zero callers repository-wide for `ApplyPaging`, `MaxPageSize` and
  `ToPaginationResultAsync`, including tests and the other two services — run the search again rather
  than trusting the earlier one
- [x] 6.2 Delete `Shared/Talim.Erp.SharedKernel/Repositories/SpecificationBuilderExtensions.cs`
- [x] 6.3 Delete `Shared/Talim.Erp.SharedKernel/Repositories/PaginationExtensions.cs`
- [x] 6.4 Keep `PaginationResult` — it is the return type every paged handler constructs, and its
  constructor guard is the reason `pageSize=0` is a 500 today rather than an empty page
- [x] 6.5 Remove the now-dangling `<see cref="SpecificationBuilderExtensions.ApplyPaging{T}"/>` reference
  if any surviving doc comment points at a deleted type; the build fails on a broken cref only when doc
  generation is on, so check the text rather than relying on the compiler
- [x] 6.6 Rebuild and confirm the deletion breaks nothing — a compile error here would mean 6.1 was wrong
