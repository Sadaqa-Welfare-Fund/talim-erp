## Why

Partner is a rich aggregate — by the house rule (`status-model-by-aggregate-richness`) its lifecycle stays a merge-model `SmartEnum`, and, mirroring sadaqa's `Asset`, each guarded transition should announce itself with a domain event. Today the compliance transitions (MoU, approval, due-diligence) already raise events with same-module handlers, but the four lifecycle transitions — `Activate`, `Suspend`, `Archive`, `Restore` — are silent. Nothing can react to a partner being suspended or archived, and the lifecycle is the one part of the aggregate with no observability. This change closes that gap. It is the events half of the Partner alignment; the activity-log half is a separate follow-up change.

## What Changes

- Add four domain events — `PartnerActivatedDomainEvent`, `PartnerSuspendedDomainEvent`, `PartnerArchivedDomainEvent`, `PartnerRestoredDomainEvent` — each carrying the partner id and the transition timestamp, following the existing `PartnerMouSignedDomainEvent` shape.
- Raise the matching event from each guarded transition in the `Partner` aggregate. The guard rules are unchanged; only the event registration is added.
- **BREAKING** (internal API) Thread an explicit `nowUtc` into the four transition methods (`Activate(nowUtc)`, `Suspend(nowUtc)`, `Archive(nowUtc)`, `Restore(nowUtc)`), sourced from `TimeProvider` in the handler — the domain reads no clock, so an event's timestamp is a caller-supplied parameter. `ChangePartnerStatusCommandHandler` passes it.
- Add one same-module `INotificationHandler<T>` per event (a logging handler, matching `PartnerGovernanceDomainEventHandlers`). Every domain event needs a handler or the Mediator generator fails the build (MSG0005), so the events and their handlers ship together.
- No change to status values, transition legality, the endpoint contract, persistence, or the read model.

## Capabilities

### New Capabilities
- `partner-lifecycle`: the guarded status machine and its transition events — states the four transitions, their legality, and the requirement that each raises a same-module domain event carrying the partner id and timestamp.

### Modified Capabilities
<!-- none — the partner lifecycle has no existing spec; this introduces it -->

## Impact

- **Domain**: `Domain/Partners/Events/` — four new event classes. `Domain/Partners/Aggregates/Partner.cs` — `Activate`/`Suspend`/`Archive`/`Restore` gain a `nowUtc` parameter and a `RegisterDomainEvent` call.
- **Application**: `Application/Features/Partners/Events/` — four new `INotificationHandler` classes (logging, may co-locate in a `PartnerLifecycleDomainEventHandlers.cs` alongside the governance handlers file). `ChangePartnerStatusCommandHandler` passes `TimeProvider.GetUtcNow()` into the transitions.
- **Tests**: partner domain unit tests assert each transition registers its event with the supplied timestamp; handler-registration is covered by the build (MSG0005) and existing dispatch tests.
- No migration (no schema change). No endpoint/DTO change.
