## Why

SRM records what people do — creations, edits, lifecycle moves, governance acts, assessment ratings — across five
activity logs, and every one of them is readable only from the record it belongs to. There is no way to ask "what
happened in this system lately", which is the question an audit reader actually has.

This change adds the endpoint that answers it. It is the last backend step before an Interaction History screen
has something to call.

## What Changes

- A new query composes the five activity logs into one reverse-chronological feed by **dispatching each log's
  cross-parent read and merging the results** — the shape `GetSrmOverviewQueryHandler` established for reading
  across aggregates in this module.
- A new endpoint `GET /srm/interactions`, paged, newest first, carrying an exact total.
- Each item carries **what happened, to what, by whom, when**: the entity type and id, the entity's name, the
  action, the description, the occurrence time and the actor.
- **The entity name is resolved at read time**, one batched lookup per entity type present on the page — at most
  five, and none for a type the page did not return. A name that cannot be resolved leaves the item without one
  rather than dropping the item.
  - Resolved rather than snapshotted deliberately: a reader of this feed wants to reach the record as it is now,
    and a renamed partner is still the same partner. The opposite call was right for an assessment criterion,
    where the name *is* the historical judgement.
- **Four filters**, all optional and combinable:
  - `entityTypes` — reuses the existing `SrmModule` SmartEnum, so a type excluded is a query never dispatched
  - `from` / `to` — the occurrence window
  - `actorUserId` — who did it
  - `action` — the action code
- **A new permission, `srm:interactions.read`**, declared in `SrmPermissionManifest`.
  - Treated as an auditing permission held by few, and the direction of that choice is the reason for it: the
    feed aggregates rows describing records a caller may not be able to open individually, so starting narrow and
    widening later is additive, while starting wide and narrowing later takes away access people already had.
  - Per-row permission filtering is deliberately **not** in this change. It stays available as a later, non-breaking
    refinement — it only removes rows — and `SrmModule` already pairs each type with its read permission, so the
    seam it would need exists.
- Page depth is bounded, per `paged-query-bounds`, and bounded a second time by what the merge costs: page `P` at
  size `S` fetches `P × S` rows from each of five logs.

Not in scope: Notes and Documents (no activity log yet — one change each, after this), the unified
`InteractionLogs` table, and anything cross-module. No frontend work.

## Capabilities

### New Capabilities

- `interaction-feed`: the system-wide, reverse-chronological read of recorded activity — what an item carries,
  how entity names are resolved and what happens when one cannot be, the filters, the exactness of the total, the
  permission that gates it, and the paging bounds the merge imposes.

### Modified Capabilities

None. The five per-log capabilities and their endpoints are untouched; this reads the same rows a second way.

## Impact

**Depends on** `srm-activity-log-cross-parent-read`, which gives the five logs the top-N filtered read and the
index this composes over. This change cannot start before it lands.

**Application** (`Services/Talim.Erp.Srm/Application/`)
- `Features/Interactions/Queries/GetInteractionFeed/` — query, handler, validator
- `Common/IInteractionEntityNameResolver` + implementation — the sibling of `ActivityActorNameResolver`, batching
  one `ListByIdsAsync` per entity type present
- `DTOs/InteractionFeedItemDto`

**Api** (`Services/Talim.Erp.Srm/Api/Endpoints/Interactions/`)
- `GetInteractionFeedEndpoint`, gated by `PermissionPolicy.For(SrmPermissions.Interactions.Read)`

**Contracts** (`Shared/Talim.Erp.ApiContracts/Srm/`)
- `Constants/InteractionApiRoutes`
- `Responses/InteractionFeedItemResponse`

**Infrastructure** (`Services/Talim.Erp.Srm/Infrastructure/`)
- `Authorization/SrmPermissions` — the new key
- `Authorization/SrmPermissionManifest` — its declaration, required by `PermissionKeyConsistencyTests`
- `Extensions/SrmModuleExtensions` — the resolver's registration

**Tests**
- Application unit tests: the merge is correct across logs, the total is the sum, filters narrow, names resolve in
  batches, an unresolvable name degrades without dropping the row
- Integration tests: the feed reads across all five logs against real Postgres, newest first, with an exact total
- The permission arch-fitness test covers the new key through the manifest

**Unaffected**: no migration, no domain change, no existing endpoint, no frontend.
