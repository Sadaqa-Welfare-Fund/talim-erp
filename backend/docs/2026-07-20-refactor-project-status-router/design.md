## Context

Project shipped with a 7-state approval machine and **command-per-transition** endpoints (each verb its own POST),
chosen because the transitions carry data (approve → actor, reject/cancel → reason). Two adjustments now:
rename two states to the app's vocabulary, and collapse to a single status router for uniformity with
Partner/Campaign. The guarded transitions on the aggregate are unchanged — this is a rename plus an endpoint-layer
reshape.

## Goals / Non-Goals

**Goals:**
- `Submitted → Proposal`, `Approved → Planned` — the app's words.
- One `PUT /{id}/status { status, reason? }` router; `reason` required only for `Rejected`.
- The activity log keeps recording every action, labelled with the new state names.

**Non-Goals:**
- No change to the transition rules, persistence shape, money context, or the on-hold axis.
- No renaming of the aggregate's transition methods or event classes (churn without value).

## Decisions

### D1 — Rename the states, not the verbs or events

Only two `ProjectStatus` members change (`Proposal`, `Planned`). The aggregate keeps `Submit()`/`Approve()`/… as
method names (a verb names an action; the resulting state is the renamed value) and keeps the event class names
(`ProjectSubmittedDomainEvent` produces `Proposal`). The activity **label** and the status projection use the new
words. Stored-by-name means the DB column now writes `Proposal`/`Planned`; the dev DB is recreated so there is no
row to migrate.

### D2 — One status router carrying an optional reason

`PUT /api/projects/{id}/status { status, reason? }`. The handler resolves the target `ProjectStatus` and routes to
the matching transition — the same routing shape as `ChangeCampaignStatusCommandHandler`, plus the reason and the
current-user actor:
```
Proposal   → Submit(nowUtc)
Planned    → Approve(actor, nowUtc)
InProgress → Start(nowUtc)
Completed  → Complete(nowUtc)
Rejected   → Reject(actor, reason, nowUtc)     reason REQUIRED
Cancelled  → Cancel(actor, reason?, nowUtc)    reason optional
Draft      → not a reachable target (born only)
```
`reason` is validated required only when `status == Rejected`. The actor comes from `ICurrentUserContext`, never
the body.

### D3 — The endpoint-axis principle gains a nuance

The house convention recorded "data-carrying transition → command-per-transition; dry → /status router". Project
now sits between: a router that carries a single bounded `reason`. This is a deliberate concession — API uniformity
with Partner/Campaign over strict verb-per-transition — and is recorded in memory as the documented exception.
Partner's approval stays command-per-transition (it carries more than a reason and is not a lifecycle move).

## Risks / Trade-offs

- **Reversing the earlier endpoint choice** → intended, at the user's call; the aggregate transitions are
  untouched, so only the thin endpoint/command layer churns.
- **Renaming stored enum values** → safe here because the dev DB is recreated; in a real deployment this would need
  a data migration (`UPDATE ... SET Status = 'Proposal' WHERE Status = 'Submitted'`), noted for the future.
- **`Cancel` loses its required reason** → by the user's decision (reason required only for `Rejected`); `Cancel`
  still accepts an optional reason and stamps it when given.

## Open Questions

None — the rename map, the router shape, and the reason rule are all fixed.
