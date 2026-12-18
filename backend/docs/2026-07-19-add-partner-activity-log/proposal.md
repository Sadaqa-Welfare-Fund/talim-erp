## Why

Partner is the rich SRM aggregate and now emits a domain event for every meaningful move — the four lifecycle
transitions (change #2) plus the compliance transitions (MoU, approval, revocation, due-diligence) and creation.
Those events are dispatched but leave no trace: nothing records *that a partner was suspended on this date by this
user*. sadaqa's `Asset` keeps exactly this — an `AssetActivityLog` written on each transition — and the house rule
(`status-model-by-aggregate-richness`) says a rich aggregate gets the same treatment. This change adds a
persisted, readable partner activity log fed by the events the aggregate already raises.

## What Changes

- Add a `PartnerActivityLog` aggregate (append-only): `PartnerId`, `Action`, `Description`, `OccurredOnUtc`, plus
  the central audit columns (`CreatedBy` is the actor, `CreatedOnUtc` the write time). A `Create` factory
  truncates the description to a bounded length, mirroring sadaqa's `ActivityLogDescription`.
- Add a bespoke `IPartnerActivityLogRepository` + `PartnerActivityLogRepository`, a `PartnerActivityLogConfiguration`
  (its own `PartnerActivityLogs` table, indexed by partner and time), a `DbSet`, DI registration, and an EF
  migration for the new table.
- Wire every existing Partner domain-event handler to append a log row instead of only logging: the four
  lifecycle handlers (from #2), the four governance handlers (MoU, approve, revoke, due-diligence), and the
  created handler. Each handler builds its action + description from the event and writes through the repository,
  using the event's `OccurredOnUtc` (no clock read). Writes are staged on the module `DbContext` and commit
  atomically with the state change via `TransactionBehavior`.
- Add a read surface: `GET /api/partners/{id}/activity` (paged, newest first), gated by `srm:partners.read`, with
  a `ListPartnerActivityQuery`, an Ardalis specification, a `PartnerActivityLogDto`/response, and a route constant.

## Capabilities

### New Capabilities
- `partner-activity-log`: the persisted, append-only partner activity log — its shape, the rule that every
  partner domain event appends exactly one record, and the paged per-partner read.

### Modified Capabilities
<!-- none — partner-lifecycle keeps its event contract unchanged; this change consumes those events -->

## Impact

- **Domain**: new `Domain/PartnerActivityLogs/` (aggregate + `Create` factory + description-truncation guard + a
  by-partner specification).
- **Application**: `Contracts/Persistence/IPartnerActivityLogRepository.cs`; the nine Partner domain-event handlers
  (`PartnerLifecycleDomainEventHandlers`, `PartnerGovernanceDomainEventHandlers`, `PartnerCreatedDomainEventHandler`)
  gain the repository and write a log row; a `Features/Partners/Queries/ListPartnerActivity/` slice (query +
  handler + mapper) and a `PartnerActivityLogDto`.
- **Infrastructure**: `PartnerActivityLogRepository`, `PartnerActivityLogConfiguration`, a `DbSet` on
  `SrmDbContext`, DI registration in `SrmModuleExtensions`, and a new EF migration (new table).
- **Api / Contracts**: `GetPartnerActivityEndpoint`, `PartnerActivityLogResponse`, `PartnerApiRoutes.Activity`.
- **Tests**: domain unit (log factory truncates, born from event data); handler unit (each event writes one row
  with the right action + timestamp); read query/endpoint (paged, newest first, scoped to the partner).
- **Migration**: one new table `PartnerActivityLogs`; no change to existing tables.
