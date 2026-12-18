## Context

Campaign is the third rich SRM aggregate; its lifecycle is a merge-model `SmartEnum`
(Draft/Planned/Active/Completed/Archived) with six guarded transitions. `CampaignCreated` already raises an event
with a logging handler; the six lifecycle transitions are silent. This change makes them announce themselves,
identically to `add-partner-lifecycle-events` (#2) — same shape, same reasons. It is change #4 of the
Partner/Campaign alignment; #5 adds the campaign activity log, consuming these events.

## Goals / Non-Goals

**Goals:**
- One domain event per lifecycle transition, carrying campaign id + timestamp, following the established shape.
- One same-module logging `INotificationHandler` per event, so the build passes and events dispatch on commit.
- Keep the domain clock-free: transitions take an explicit `nowUtc`.

**Non-Goals:**
- No activity-log persistence (that is #5, `add-campaign-activity-log`).
- No change to status values, transition legality, the status endpoint, persistence, or the read model.
- No cross-module integration event — same-module, in-process.

## Decisions

### D1 — Mirror the Partner lifecycle-events change exactly

Six distinct event types (`CampaignPlannedDomainEvent`, `CampaignActivatedDomainEvent`,
`CampaignCompletedDomainEvent`, `CampaignReopenedDomainEvent`, `CampaignArchivedDomainEvent`,
`CampaignRestoredDomainEvent`), each `: DomainEventBase` with `(Guid campaignId, DateTimeOffset occurredOnUtc)`,
matching `CampaignCreatedDomainEvent` and the Partner lifecycle events. Per-intent events (one type per move),
not a single `CampaignStatusChangedDomainEvent`, for the same reasons the Partner change settled on: consistency
with the created event, and a handler can subscribe to exactly the transition it cares about.

### D2 — Transitions take an explicit `nowUtc`

`Plan()`, `Activate()`, `Complete()`, `Reopen()`, `Archive()`, `Restore()` become `Plan(DateTimeOffset nowUtc)`
etc. The aggregate must not read the clock (house rule, enforced by the fitness tests), and an event carries a
timestamp, so the handler supplies it from `TimeProvider.GetUtcNow()`. `Campaign.Create` already takes a `nowUtc`
for `CampaignCreatedDomainEvent`, so this is the same pattern extended to the transitions.
`ChangeCampaignStatusCommandHandler` gains the `TimeProvider` dependency and passes the timestamp into whichever
of the six it routes to.

### D3 — Handlers are logging no-ops, co-located

Each event gets an `INotificationHandler` that logs, in a single
`Application/Features/Campaigns/Events/CampaignLifecycleDomainEventHandlers.cs`, mirroring how the Partner
lifecycle handlers first shipped (logging) before #3 gave them a body. The handler is mandatory: the Mediator
generator fails the build (MSG0005) if an `INotification` has no handler (`domain-event-needs-handler`), so event
+ handler are one indivisible unit. #5 (`add-campaign-activity-log`) will evolve these handlers to write a log
row, exactly as #3 did for Partner — keeping them logging-only here preserves the small-sequential-change split.

### D4 — Guard stays; events fire only on a real move

The transitions already reject illegal moves before mutating. The `RegisterDomainEvent` call goes after the guard
and the state change, so a rejected transition raises nothing. `Archive` is unconditional except when already
Archived (its existing guard). None of the six is a restate-current-status no-op, so no extra equality guard is
needed.

## Risks / Trade-offs

- **Signature change to the six transitions is BREAKING for internal callers** → the callers are
  `ChangeCampaignStatusCommandHandler` and the campaign domain unit tests. The compiler pins every call site; the
  change is compiler-guided and contained to one module.
- **Six transitions vs Partner's four** → Campaign's richer progress axis (Plan/Complete/Reopen) is exactly why
  it earns the events; the extra two are mechanical repeats of the same pattern.
- **The merge-model Restore/Reopen defect (Restore loses the Completed progress)** → out of scope; unchanged. The
  `CampaignRestoredDomainEvent` announces "restored", not "restored to X", so it does not bake the defect into the
  event contract. This is the accepted cost recorded in the campaign core design (D4 there).
- **Logging-only handlers add little today** → accepted; they are the mandatory build unit and the seam #5 plugs
  the activity log into.

## Open Questions

None. Scope is the events only; the activity log is the next change.
