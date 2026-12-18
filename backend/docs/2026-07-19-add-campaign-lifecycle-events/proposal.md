## Why

Campaign is a rich SRM aggregate — by the house rule (`status-model-by-aggregate-richness`) its lifecycle is a
merge-model `SmartEnum`, and, mirroring sadaqa's `Asset` and the Partner treatment just shipped, each guarded
transition should announce itself with a domain event. Today `CampaignCreated` raises an event with a handler,
but the six lifecycle transitions — `Plan`, `Activate`, `Complete`, `Reopen`, `Archive`, `Restore` — are silent.
Nothing can react to a campaign being completed or archived, and the lifecycle is the one part of the aggregate
with no observability. This change closes that gap, identically to `add-partner-lifecycle-events`. It is the
events half of the Campaign alignment; the activity-log half (`add-campaign-activity-log`) is the follow-up.

## What Changes

- Add six domain events — `CampaignPlannedDomainEvent`, `CampaignActivatedDomainEvent`,
  `CampaignCompletedDomainEvent`, `CampaignReopenedDomainEvent`, `CampaignArchivedDomainEvent`,
  `CampaignRestoredDomainEvent` — each carrying the campaign id and the transition timestamp, following the
  `CampaignCreatedDomainEvent` / `PartnerActivatedDomainEvent` shape.
- Raise the matching event from each guarded transition in the `Campaign` aggregate. The guard rules are
  unchanged; only the event registration is added.
- **BREAKING** (internal API) Thread an explicit `nowUtc` into the six transition methods (`Plan(nowUtc)`,
  `Activate(nowUtc)`, `Complete(nowUtc)`, `Reopen(nowUtc)`, `Archive(nowUtc)`, `Restore(nowUtc)`), sourced from
  `TimeProvider` in the handler — the domain reads no clock, so an event's timestamp is a caller-supplied
  parameter. `ChangeCampaignStatusCommandHandler` passes it.
- Add one same-module `INotificationHandler<T>` per event (a logging handler, matching Partner's lifecycle
  handlers as first shipped, and `CampaignCreatedDomainEventHandler`). Every domain event needs a handler or the
  Mediator generator fails the build (MSG0005), so the events and their handlers ship together.
- No change to status values, transition legality, the endpoint contract, persistence, or the read model.

## Capabilities

### New Capabilities
- `campaign-lifecycle`: the guarded status machine and its transition events — states the six transitions, their
  legality, and the requirement that each raises a same-module domain event carrying the campaign id and timestamp.

### Modified Capabilities
<!-- none — the campaign lifecycle has no existing spec; this introduces it -->

## Impact

- **Domain**: `Domain/Campaigns/Events/` — six new event classes. `Domain/Campaigns/Aggregates/Campaign.cs` —
  `Plan`/`Activate`/`Complete`/`Reopen`/`Archive`/`Restore` gain a `nowUtc` parameter and a `RegisterDomainEvent`
  call.
- **Application**: `Application/Features/Campaigns/Events/` — six new `INotificationHandler` classes (logging;
  co-located in a `CampaignLifecycleDomainEventHandlers.cs`). `ChangeCampaignStatusCommandHandler` injects
  `TimeProvider` and passes `GetUtcNow()` into the routed transition.
- **Tests**: campaign domain unit tests assert each transition registers its event with the supplied timestamp,
  and that a rejected transition raises none; handler registration is proven by the build (MSG0005).
- No migration (no schema change). No endpoint/DTO change.
