## Context

Change #2 gave Partner a domain event per lifecycle transition; the compliance events (MoU, approve, revoke,
due-diligence) and creation already existed. All nine currently have logging-only handlers. sadaqa's `Asset`
persists an `AssetActivityLog` on each transition and exposes it as a timeline; the house rule
(`status-model-by-aggregate-richness`) says Partner gets the same. This change adds the persisted log, feeds it
from the events the aggregate already raises, and exposes a paged read. It is change #3 of the Partner/Campaign
alignment; #5 mirrors it for Campaign.

## Goals / Non-Goals

**Goals:**
- One append-only `PartnerActivityLog` row per partner domain event, written in the event handler, atomic with the
  state change.
- A paged, newest-first read of a partner's log.
- Bespoke aggregate + repository, following the SRM per-aggregate convention.

**Non-Goals:**
- No cross-module integration event; the log is same-module and in-process.
- No edit/delete of log rows — append-only by construction.
- No shared `ActivityLog<T>` base yet; `CampaignActivityLog` (#5) will mirror this, and a base is promoted only if
  a third consumer appears (YAGNI, per the bespoke-per-aggregate convention).
- No change to the partner event contract or the transition logic.

## Decisions

### D1 — Write in the event handlers, not the command handlers

The nine handlers already exist (from #2 and earlier) and each knows its action from the event *type*. Evolving
them to persist a row keeps the write path decoupled from any particular command and atomic with the state change:
a handler runs inside `TransactionBehavior`'s pre-commit domain-event dispatch, on the same module `DbContext`, so
`repository.AddAsync` stages the row and the behavior's single flush+commit persists it with the aggregate change
(`repository-save-is-noop`). The sadaqa alternative — writing in `ChangeAssetStatusHandler` — was rejected: it
logs only the command path and would miss any future transition source, and it splits the "what happened" knowledge
away from the event that carries it.

### D2 — `OccurredOnUtc` comes from the event; the actor comes from audit

The domain reads no clock, so the log's `OccurredOnUtc` is the event's `OccurredOnUtc` (the `nowUtc` the command
handler already threads in for #2's events, and the existing timestamp on the compliance/created events). The
*actor* is not a bespoke `PerformedBy` field (as in sadaqa) but the central `CreatedBy` audit column stamped by
`AuditableEntityInterceptor` — sadaqa already has the interceptor, and a hand-written actor field would duplicate
it and risk drifting from the real writer. So `PartnerActivityLog : AuditableEntity, IAggregateRoot`.

### D3 — Bespoke aggregate in its own folder, append-only factory

`PartnerActivityLog` is its own aggregate root (a repository operates on it), so it lives in
`Domain/PartnerActivityLogs/` per `domain-folder-per-aggregate`, not under `Domain/Partners/`. It exposes a
`private` ctor and a `Create(partnerId, action, description, occurredOnUtc)` factory that truncates the
description through a small `ActivityLogDescription`-style guard (bounded max, one place), mirroring sadaqa. No
setters, no mutation — the row is written once. `Action` is a plain string set from the handler (the closed set of
action codes is documented in the spec, not modelled as a SmartEnum: nothing branches on it, so by the catalogue
D-rule it is not a SmartEnum).

### D4 — Description strings are built in the handler from the event

Each handler composes a short human description (e.g. "Partner suspended", "Due-diligence changed to Completed",
"Approved for new projects"). The `DueDiligenceChanged` event already carries the new status; the others carry
enough (id, timestamp, and for created, the name). Descriptions are English and terse — the log is an audit trail,
not a localized UI string; the UI can re-render from the action code if it wants.

### D5 — The read is a thin paged query, `srm:partners.read`

`GET /api/partners/{id}/activity` reuses the partner read permission — the activity is a facet of reading a
partner, not a separate capability to gate. `ListPartnerActivityQuery(partnerId, page, size)` runs a
`PartnerActivityByPartnerIdSpecification` ordered by `OccurredOnUtc` descending; `CountAsync` shares the spec so
the total reflects the whole log. The item DTO carries action, description, `OccurredOnUtc` and `CreatedBy`
(the actor). No name-resolution or catalogue joins — the log is self-contained text.

## Risks / Trade-offs

- **A failing log write would roll back the whole command** → correct and intended: the log is part of the same
  unit of work, so an activity row and its state change are all-or-nothing. A log-write bug surfaces loudly rather
  than silently losing history.
- **Nine handlers gaining a dependency is broad** → but mechanical and uniform; each is the same three-line
  change (build description, `Create`, `AddAsync`). The logging calls can stay alongside the write or be dropped.
- **Descriptions are un-localized English** → accepted; the action code is the stable, machine-readable field and
  the UI can localize from it. Storing a localized string would freeze a locale into the audit trail.
- **`Approved`/`ApprovalRevoked`/`DueDiligenceChanged` handlers currently live in one governance file** → they
  keep living there; only their bodies change. The file stays the governance handlers, now log-writing.

## Open Questions

None — scope, write location (event handlers), event coverage (all nine), and the read endpoint are settled.
