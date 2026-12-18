## Context

Change #4 gave Campaign a domain event per lifecycle transition; `CampaignCreated` already existed. All seven have
logging-only handlers. This change persists a `CampaignActivityLog` fed by those events and exposes a paged read —
the exact mirror of `add-partner-activity-log` (#3), and the last change of the Partner/Campaign alignment.
Campaign has no compliance surface, so its log covers seven actions (created + six lifecycle) versus Partner's
nine.

## Goals / Non-Goals

**Goals:**
- One append-only `CampaignActivityLog` row per campaign domain event, written in the event handler, atomic with
  the state change.
- A paged, newest-first read of a campaign's log.
- Bespoke aggregate + repository, slice-local, following #3.

**Non-Goals:**
- No cross-module integration event; same-module, in-process.
- No edit/delete of log rows — append-only.
- No shared `ActivityLog` base with Partner. Each log is slice-local with its own `MaxDescriptionLength` (the
  folder-refactor decision on Partner): the max guards that log's own column, not a house rule. A base is promoted
  only if a real third consumer with identical needs appears.
- No change to the campaign event contract or the transition logic.

## Decisions

### D1 — Mirror the Partner activity-log change

Same shape as #3: write in the event handlers (decoupled from the command path, atomic via `TransactionBehavior`);
`OccurredOnUtc` from the event; actor from the `CreatedBy` audit column, so `CampaignActivityLog : AuditableEntity,
IAggregateRoot`. The alternative (writing in `ChangeCampaignStatusCommandHandler`) was rejected for #3's reasons —
it would miss the created event and any non-command transition source.

### D2 — Slice-local aggregate, in the Campaign folder

`CampaignActivityLog` lives in `Domain/Campaigns/Aggregates/` (not its own `Domain/CampaignActivityLogs/` folder),
matching where Partner's log ended up after its folder refactor — the log is part of the Campaign feature slice.
It exposes a `private` ctor and `Create(campaignId, action, description, occurredOnUtc)` that truncates via a
slice-local `public const int MaxDescriptionLength` (inline `desc[..Max]`), with no shared `ActivityLogDescription`
helper. `Action` is a plain string (the closed set of codes is documented in the spec, not a SmartEnum — nothing
branches on it).

### D3 — Descriptions built in the handler, English and terse

Each handler composes a short description (e.g. "Campaign completed", "Campaign reopened", "Campaign created:
'<name>'"). The log is an audit trail, not a localized UI string; the UI localizes from the action code. The
created event carries the name; the lifecycle events carry only id + timestamp, which is enough.

### D4 — The read is a thin paged query, `srm:campaigns.read`

`GET /api/campaigns/{id}/activity` reuses the campaign read permission — activity is a facet of reading a
campaign. `ListCampaignActivityQuery(campaignId, page, size)` runs a `CampaignActivityByCampaignIdSpecification`
ordered by `OccurredOnUtc` descending; `CountAsync` shares the spec so the total reflects the whole log. The item
DTO carries action, description, `OccurredOnUtc` and `CreatedBy`. No catalogue joins — the log is self-contained
text.

## Risks / Trade-offs

- **A failing log write rolls back the whole command** → intended; the log and its state change are one unit of
  work, all-or-nothing.
- **Seven handlers gaining a dependency** → mechanical and uniform; each is the same three-line change.
- **Descriptions are un-localized English** → accepted; the action code is the stable machine-readable field.
- **Two near-identical activity-log aggregates (Partner + Campaign) with no shared base** → accepted, and
  deliberate per the folder-refactor decision: each guards its own column and lives in its own slice. If a third
  identical consumer appears, promote a base then, not speculatively.

## Open Questions

None — scope, write location (event handlers), event coverage (all seven), permission (`srm:campaigns.read`), and
slice-local aggregate are all settled by the Partner precedent and the folder-refactor decision.
