## Context

Legacy `Delayed` / `On Hold` are progress-orthogonal — a project can be `InProgress` and paused, or past its end
while still `Approved`. Modelling them as status values would conflate two independent axes (the same D4 trap the
whole SRM state-machine work avoided). This change adds a **health axis** beside the progress machine: a stored
`IsOnHold` flag and a derived `IsDelayed`.

## Goals / Non-Goals

**Goals:**
- `IsOnHold` — an explicit human pause, flippable, orthogonal to status.
- `IsDelayed` — derived, never stored, never a background job.
- The activity log keeps recording every action (Hold / Resume included).

**Non-Goals:**
- No new status value. The progress enum is untouched.
- No auto-transition on delay (a delayed project does not change status).

## Decisions

### D1 — `IsOnHold` is a two-axis boolean, `Hold`/`Resume`, not a status

`Project.IsOnHold` mirrors the directory two-axis pattern (contact `IsActive`, sadaqa `Supplier`): a bare bool,
`Hold(nowUtc)` / `Resume(nowUtc)` idempotent methods, no illegal move. It is invoked through its own
`POST .../hold { isOnHold }` endpoint — orthogonal to the status machine, so it does not travel on `/status`. It
raises `ProjectOnHeldDomainEvent` / `ProjectResumedDomainEvent` so the activity log stays complete (Hold on an
already-held project is a no-op and raises nothing).

### D2 — `IsDelayed` is computed, never stored

Delay is a function of the clock and the data, so storing it would need a job to keep it true — the classic trap.
It is derived at read time: `IsDelayed = EndDate is not null && EndDate < nowUtc && Status not in {Completed,
Rejected, Cancelled}`. An ongoing project (no end) is never delayed. The mapper computes it from `TimeProvider`,
so it is always current and needs no column and no scheduler.

### D3 — On-hold is not a status, so it never blocks a transition

Being on hold does not gate `Approve`/`Start`/`Complete` — those guard on the progress status only. Hold is a
visibility/health statement layered over whatever progress state the project is in. (A future rule "cannot
complete while on hold" is additive and out of scope.)

## Risks / Trade-offs

- **`IsDelayed` needs `nowUtc` in the mapper** → the read handlers pass `TimeProvider.GetUtcNow()` into the
  mapper; the domain still reads no clock. A list computes it once per row against a single `nowUtc`.
- **Two more events + handlers** → the activity log gains `OnHold`/`Resumed`; the mandatory-handler rule
  (`domain-event-needs-handler`) is satisfied by the two log-writing handlers.

## Open Questions

None — health axis (stored `IsOnHold` + derived `IsDelayed`) is the whole design; the progress machine is
deliberately untouched.
