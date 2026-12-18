## Why

Campaign is a rich SRM aggregate and now emits a domain event for every move — creation plus the six lifecycle
transitions (change #4). Those events are dispatched but leave no trace: nothing records *that a campaign was
completed on this date by this user*. sadaqa's `Asset` keeps an `AssetActivityLog` written on each transition, and
the house rule (`status-model-by-aggregate-richness`) says a rich aggregate gets the same. This change adds a
persisted, readable campaign activity log fed by the events the aggregate already raises — the exact mirror of
`add-partner-activity-log` (#3), and the last of the Partner/Campaign alignment.

## What Changes

- Add a `CampaignActivityLog` aggregate (append-only): `CampaignId`, `Action`, `Description`, `OccurredOnUtc`,
  plus the central audit columns (`CreatedBy` is the actor, `CreatedOnUtc` the write time). A `Create` factory
  truncates the description to a bounded length, with a slice-local `MaxDescriptionLength` const guarding its own
  column (the folder-refactor decision: each log owns its max, no shared helper).
- Add a bespoke `ICampaignActivityLogRepository` + `CampaignActivityLogRepository`, a
  `CampaignActivityLogConfiguration` (its own `CampaignActivityLogs` table, indexed by campaign and time), a
  `DbSet`, DI registration, and an EF migration for the new table.
- Wire every existing Campaign domain-event handler to append a log row instead of only logging: the created
  handler and the six lifecycle handlers (from #4). Each builds its action + description from the event and writes
  through the repository, using the event's `OccurredOnUtc` (no clock read). Writes are staged on the module
  `DbContext` and commit atomically with the state change via `TransactionBehavior`.
- Add a read surface: `GET /api/campaigns/{id}/activity` (paged, newest first), gated by `srm:campaigns.read`,
  with a `ListCampaignActivityQuery`, an Ardalis specification, a `CampaignActivityLogDto`/response, and a route
  constant.

## Capabilities

### New Capabilities
- `campaign-activity-log`: the persisted, append-only campaign activity log — its shape, the rule that every
  campaign domain event appends exactly one record, and the paged per-campaign read.

### Modified Capabilities
<!-- none — campaign-lifecycle keeps its event contract unchanged; this change consumes those events -->

## Impact

- **Domain**: new `Domain/Campaigns/Aggregates/CampaignActivityLog.cs` (slice-local, `Create` factory +
  `MaxDescriptionLength` const + inline truncate) and `Domain/Campaigns/Specifications/CampaignActivityByCampaignIdSpecification.cs`.
- **Application**: `Contracts/Persistence/ICampaignActivityLogRepository.cs`; the seven Campaign domain-event
  handlers (`CampaignCreatedDomainEventHandler`, `CampaignLifecycleDomainEventHandlers`) gain the repository and
  write a log row; a `Features/Campaigns/Queries/ListCampaignActivity/` slice (query + handler) and a
  `CampaignActivityLogDto`.
- **Infrastructure**: `CampaignActivityLogRepository`, `CampaignActivityLogConfiguration`, a `DbSet` on
  `SrmDbContext`, DI registration in `SrmModuleExtensions`, and a new EF migration (new table).
- **Api / Contracts**: `GetCampaignActivityEndpoint`, `CampaignActivityLogResponse`, `CampaignApiRoutes.Activity`.
- **Tests**: domain unit (log factory truncates, born from event data); handler unit (each of the seven events
  writes one row with the right action + timestamp); read query/spec (paged, newest first, scoped to the campaign).
- **Migration**: one new table `CampaignActivityLogs`; no change to existing tables.
