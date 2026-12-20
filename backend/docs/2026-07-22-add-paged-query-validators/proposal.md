## Why

Five of the eight paged read endpoints accept unbounded paging input. `GET /api/projects` and all four
activity endpoints (`/api/partners/{id}/activity`, `/api/projects/{id}/activity`,
`/api/contacts/{id}/activity`, `/api/campaigns/{id}/activity`) reach their specification's
`Skip((pageNumber - 1) * pageSize).Take(pageSize)` with whatever the caller sent. A large `pageSize`
dumps the table — the only one of these that leaks data. The rest are 500s on a read endpoint:
`pageSize=0` and `pageNumber=0` throw from `PaginationResult`'s own constructor guard, which every
handler reaches by constructing the record directly; a negative `pageSize` throws at query time; and a
large enough `pageNumber` overflows the int32 offset into a negative `OFFSET`.

`ListPartners`, `ListContacts` and `ListCampaigns` already carry the guard as a query validator, with an
explanatory comment about the overflow. The rule is understood; it was simply never applied to the other
five. It stayed invisible because `ValidationBehavior` fails open: with no registered validator for a
request, the pipeline forwards it unchecked, so nothing fails at build, test or runtime.

No spec states the bounds. The three correct implementations encode a rule that exists nowhere in the
specification, which is why the next paged read was free to omit it — and did, five times.

The backend is the only enforcement point. No client-side clamping is assumed, relied on, or verified as
part of this change: every request reaching a paged endpoint is treated as arbitrary. That raises the bar on
the backend's own proof — a validator that exists but bounds the wrong range is indistinguishable from a
correct one unless something exercises it.

## What Changes

- Introduce a single spec requirement governing paging bounds for every paged read, so the rule has one
  written home instead of living only in three copied validators.
- Add query validators for the five unguarded paged reads: `ListProjectsQuery`, `ListPartnerActivityQuery`,
  `ListProjectActivityQuery`, `ListContactActivityQuery`, `ListCampaignActivityQuery`. Each rejects
  `pageNumber < 1`, `pageSize` outside `1..100`, and any combination whose offset would overflow int32 —
  matching the three existing validators exactly.
- Add one parameterised conformance test that discovers every paged query type by return type, resolves its
  validator from the container, and asserts the full set of bound violations is rejected. It covers all
  eight paged reads — the five being fixed and the three already correct — and fails for a paged query with
  no validator at all, so it subsumes a separate existence check.
- Delete the dead paging subsystem in `SharedKernel`: `SpecificationBuilderExtensions` (`ApplyPaging`
  plus `MaxPageSize = 200`) and `PaginationExtensions` (`ToPaginationResultAsync`). Both have zero
  callers anywhere in the repository. They encode the opposite contract to the one this change
  publishes — they clamp an oversized page silently where the validators reject it with a 400 — and
  `MaxPageSize = 200` is a second, contradictory answer to the ceiling this change sets at 100.
- No change to the three existing validators, to any handler, specification, endpoint or DI registration.
  Validators are picked up by assembly scanning.
- Not breaking in the contract sense. Requests inside the bounds behave identically; requests outside them
  move from dump/empty/500 to a 400 with a validation message.

## Capabilities

### New Capabilities

- `paged-query-bounds`: the bounds every paged read enforces on `pageNumber` and `pageSize`, the rejection
  behavior when they are exceeded, and the requirement that every paged query be proven to enforce them —
  covering the four list reads and the four activity reads uniformly.

### Modified Capabilities

None. The affected specs (`project-api`, `partner-activity-log`, `project-activity-log`,
`contact-activity-log`, `campaign-activity-log`, `partner-list-filters`, `contact-list-filters`) describe
what each list returns and how it is filtered; none of them states paging bounds today, so none of their
requirements change. The new capability is the first written statement of the rule and applies across all
of them.

## Impact

**New files** (five validators, one conformance test):

- `Application/Features/Projects/Queries/ListProjects/ListProjectsQueryValidator.cs`
- `Application/Features/Partners/Queries/ListPartnerActivity/ListPartnerActivityQueryValidator.cs`
- `Application/Features/Projects/Queries/ListProjectActivity/ListProjectActivityQueryValidator.cs`
- `Application/Features/Contacts/Queries/ListContactActivity/ListContactActivityQueryValidator.cs`
- `Application/Features/Campaigns/Queries/ListCampaignActivity/ListCampaignActivityQueryValidator.cs`
- a parameterised paging-bounds conformance test over every paged query type

**Deleted files** (dead, zero callers):

- `Shared/Talim.Erp.SharedKernel/Repositories/SpecificationBuilderExtensions.cs`
- `Shared/Talim.Erp.SharedKernel/Repositories/PaginationExtensions.cs`

**Endpoints whose error behavior changes** — out-of-bounds paging now returns 400 instead of dumping
the table or failing with a 500:

- `GET /api/projects`
- `GET /api/partners/{id}/activity`
- `GET /api/projects/{id}/activity`
- `GET /api/contacts/{id}/activity`
- `GET /api/campaigns/{id}/activity`

**Endpoints newly covered by proof, unchanged in behavior** — already correct, now asserted rather than
assumed:

- `GET /api/partners`, `GET /api/contacts`, `GET /api/campaigns`

**Unchanged**: all handlers, all specifications, all endpoints, DI wiring, and the
`ListPartners`/`ListContacts`/`ListCampaigns` validators. The deleted helpers are removed rather than
adopted, so nothing that runs today changes behavior — they never ran. `PaginationResult` itself stays:
it is the return type every paged handler constructs, and its constructor guard is what turns
`pageSize=0` into a 500 today.

**Client-visible**: a caller requesting `pageSize > 100` on the five affected endpoints gets a 400 where it
previously got a large page. The three already-guarded lists have enforced this ceiling since they shipped,
so `1..100` is not a new limit on the API surface — only a newly consistent one. Clients are expected to
respect the documented bounds; the API does not widen them to accommodate a caller that does not.
