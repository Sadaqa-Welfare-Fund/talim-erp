## Context

`add-project-on-hold` shipped pause as a bare, always-legal boolean (`IsOnHold`, `Hold`/`Resume`, `POST /hold`)
that gated nothing and carried no audit. Walking the real domain refined the rule without changing the axis: pause
is still orthogonal to progress (a flag, never a status — the combinatorial `phase × paused` argument holds), but
it is bounded to live phases, blocks advancing, is always abortable, carries audit, and freezes the delay clock.
This change reshapes the same axis; it does not introduce a new one.

## Goals / Non-Goals

**Goals:**
- App vocabulary: **Paused** (rename the whole axis).
- Pause only in a live phase; resume before advancing; abort always allowed.
- Pause audit (reason/who/when); delay frozen while paused.

**Non-Goals:**
- No new status value; the progress machine's states are untouched (the router owns their names).
- No change to `ongoing` (nullable end) or to the money context.
- No "auto-resume" or scheduled un-pause — resume is an explicit act.

## Decisions

### D1 — Pause stays a flag, now bounded and audited

`IsOnHold → IsPaused`; `Hold → Pause(string reason, Guid? actor, DateTimeOffset nowUtc)`; `Resume(nowUtc)` kept.
Pause is legal only when `Status ∈ { Proposal, Planned, InProgress }` — a Draft has nothing to pause and a terminal
project (Rejected/Completed/Cancelled) is done. Pausing outside that set is a `BusinessRuleViolationException`.
`Pause` stamps `PauseReason` (required, trimmed), `PausedByUserId`, `PausedOnUtc`; `Resume` clears the three (their
permanent home is the activity log). Pause is still idempotent — pausing an already-paused project is a no-op that
raises nothing; the same for resuming a running one.

### D2 — Pause freezes advance, never abort

The advance transitions guard on the flag:
```
Approve   if (IsPaused) reject "resume before advancing"
Start     if (IsPaused) reject
Complete  if (IsPaused) reject
Reject    allowed while paused   (aborting is never blocked)
Cancel    allowed while paused
```
"Paused" means *nothing progresses until resumed* — but a sponsor pulling out mid-pause must be able to cancel
without a ceremonial resume first. Abort is orthogonal to pause; advance is not.

### D3 — Delay is pause-aware

```
IsDelayed = Period.EndDate is {} end
         && end < nowUtc
         && Status not terminal
         && !IsPaused          ← new term
```
A paused project has a frozen clock, so a passed end during a pause is not the team's fault — it does not read as
delayed. Still computed at read time from `TimeProvider`; still never a column.

### D4 — Two endpoints, reason on pause only

`POST /api/projects/{id}/pause { reason }` and `POST /api/projects/{id}/resume` (no body), both
`srm:projects.manage`, both return the whole project. Splitting them keeps the asymmetry honest — pause carries a
required reason and an actor, resume carries nothing — instead of a `{ isPaused, reason? }` bag where reason is
conditionally required. Actor comes from the current-user context, never the body.

### D5 — Supersedes on-hold, no data migration

This renames the column (`IsOnHold → IsPaused`) and adds three audit columns. In a real deployment that is a
rename + add migration; here the dev DB is recreated, so the migration is regenerated clean with no backfill. The
`add-project-on-hold` change stays archived as the axis's first cut — this refines it forward, it is not a revert.

## Risks / Trade-offs

- **Churn over just-shipped code** → intended; the axis was shipped deliberately as a first cut and refined once
  the domain rules were talked through. The aggregate's transition methods keep their names.
- **Advance-guard couples pause to the machine** → contained: the guard is a single `if (IsPaused)` at the top of
  three methods, expressed in the pause requirement (not the machine requirement), so it does not collide with the
  router's rewrite of the machine.
- **Reason required on pause** → a pause without a stated cause is rarely actionable; requiring it matches
  reject/cancel, which already demand a reason.

## Open Questions

None — floor (Proposal), ceiling (pre-terminal), advance-freeze/abort-allow, pause-aware delay, audit fields, and
the two-endpoint shape are all fixed.
