## Context

Partner is the rich SRM aggregate. Per `status-model-by-aggregate-richness`, its lifecycle stays a merge-model
`SmartEnum` (Draft/Active/Suspended/Archived) with guarded transitions, and — like sadaqa's `Asset` — each
transition should raise a domain event. The compliance transitions already do (`PartnerMouSignedDomainEvent`,
`PartnerApprovedForNewProjectsDomainEvent`, `PartnerApprovalRevokedDomainEvent`,
`PartnerDueDiligenceChangedDomainEvent`), each with a logging `INotificationHandler` in
`PartnerGovernanceDomainEventHandlers`. The four lifecycle transitions (`Activate`, `Suspend`, `Archive`,
`Restore`) are the exception — silent. This change makes them consistent. It is change #2 of the Partner/Campaign
alignment; #3 adds the activity log.

## Goals / Non-Goals

**Goals:**
- One domain event per lifecycle transition, carrying partner id + timestamp, following the established event
  shape.
- One same-module `INotificationHandler` per event (logging), so the build passes and events dispatch on commit.
- Keep the domain clock-free: transitions take an explicit `nowUtc`.

**Non-Goals:**
- No activity-log persistence (that is change #3, `add-partner-activity-log`).
- No change to status values, transition legality, the status endpoint, persistence, or the read model.
- No cross-module integration event — these stay in-process, same-module (a later change may translate one via
  `IIntegrationEventPublisher` if a consumer appears).

## Decisions

### D1 — Events mirror the compliance-event shape, not a generic "status changed"

Four distinct event types (`PartnerActivatedDomainEvent`, `PartnerSuspendedDomainEvent`,
`PartnerArchivedDomainEvent`, `PartnerRestoredDomainEvent`), each `: DomainEventBase` with `(Guid partnerId,
DateTimeOffset occurredOnUtc)`, matching `PartnerMouSignedDomainEvent`. A single `PartnerStatusChangedDomainEvent`
carrying from/to was considered and rejected: the compliance events are already per-intent (one type per move),
and per-type events let a handler subscribe to exactly the transition it cares about without branching on an
enum. Consistency with the four existing event types wins.

### D2 — Transitions take an explicit `nowUtc`

`Activate()`, `Suspend()`, `Archive()`, `Restore()` become `Activate(DateTimeOffset nowUtc)` etc. The aggregate
must not read the clock (house rule; enforced by the fitness tests), and an event carries a timestamp, so the
handler supplies it from `TimeProvider.GetUtcNow()`. This mirrors `SignMou(nowUtc, …)` and
`SetDueDiligenceStatus(status, nowUtc)`. `ChangePartnerStatusCommandHandler` already has no `TimeProvider`
injected today — it gains the dependency and passes the timestamp into whichever transition it routes to.

### D3 — Handlers are logging no-ops, co-located with the governance handlers

Each event gets an `INotificationHandler` that logs, identical in spirit to
`PartnerGovernanceDomainEventHandlers`. They live in a sibling file
`Application/Features/Partners/Events/PartnerLifecycleDomainEventHandlers.cs`. The handler is mandatory, not
decorative: the Mediator source generator fails the build (MSG0005) if an `INotification` has no handler
(`domain-event-needs-handler`), so event + handler are one indivisible unit in this change.

### D4 — No-op guard stays; events fire only on a real move

The transitions already reject illegal moves before mutating. The `RegisterDomainEvent` call goes after the
guard and the state change, so a rejected transition raises nothing. `Archive` is unconditional except when
already Archived (its existing guard), so it fires on every real archive. No transition is a "restate the current
status" no-op the way `SetDueDiligenceStatus` is, so no extra equality guard is needed.

## Risks / Trade-offs

- **Signature change to the four transitions is BREAKING for internal callers** → the only caller is
  `ChangePartnerStatusCommandHandler` (and the domain unit tests). The compiler pins every call site; the change
  is compiler-guided and contained to one module.
- **Restore hardcodes the target to Active (existing merge-model defect)** → out of scope here; unchanged. The
  `PartnerRestoredDomainEvent` announces "restored", not "restored to X", so it does not bake the defect into the
  event contract. Fixing Restore-remembers-prior-state stays a separate additive change.
- **Logging-only handlers add little today** → accepted; they are the mandatory build unit and the seam a real
  reaction (or the activity log in #3) plugs into. The activity-log change will either add its own handler or
  write in the command handler; either way these logging handlers remain valid.

## Open Questions

None. Scope is deliberately the events only; the activity log is the next change.
