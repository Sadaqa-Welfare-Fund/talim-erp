## Context

`refine-project-pause` chose two endpoints because a required pause reason made pause and resume asymmetric. Making
the reason optional dissolves that asymmetry: pause and resume become two settings of one boolean flag, which is
exactly the shape the house already uses for a boolean health axis (Contact `POST .../active { isActive }`). This
change merges the two endpoints and relaxes the reason. The aggregate and every pause rule are untouched.

## Goals / Non-Goals

**Goals:**
- One `POST /{id}/pause { isPaused, reason? }` for the whole pause axis.
- Optional pause reason (mirrors `Cancel`).
- Align with the Contact `/active` convention and the status router (state in the body).

**Non-Goals:**
- No change to the pause floor (Proposal), the advance-guard, the abort-allowance, or `IsDelayed` freezing.
- No change to `Resume`'s clearing of the audit fields.
- No new status value; pause stays an orthogonal flag.

## Decisions

### D1 — One flag endpoint, `isPaused` routes

`POST /api/projects/{id}/pause { isPaused, reason? }`. `isPaused = true` → `Pause(reason, actor, nowUtc)`;
`isPaused = false` → `Resume(nowUtc)`. A `reason` supplied with `isPaused = false` is ignored (resume carries no
data). This is the Contact `/active` shape with an extra optional payload — the boolean names the intent, the body
carries it. Method stays `POST` (not `PUT`): it is an action on the flag, not an idempotent full-replace of a
resource, matching Contact `/active`.

### D2 — Pause reason is optional

`Pause(string? reason, …)` drops the required-reason guard and stamps the trimmed reason only when present —
identical to `Cancel`. The activity log writes `"Project paused."` when no reason is given, `"Project paused:
<reason>"` otherwise. `ProjectPausedDomainEvent.Reason` becomes nullable.

### D3 — Merge the two commands into one

`PauseProjectCommand` + `ResumeProjectCommand` collapse into `SetProjectPauseCommand(Id, bool IsPaused, string?
Reason)` with a single handler that loads (NotFound), routes on `IsPaused`, updates, and returns the DTO. The
validator keeps only a `reason` max-length rule (no required-reason). This mirrors the merge already familiar from
the old `SetProjectHold` shape — now with the correct rules on top.

## Risks / Trade-offs

- **Reverts a just-shipped split** → intended; the split's sole justification (required reason) is being removed on
  purpose. Pure endpoint/command churn — the domain methods and rules stay.
- **`reason` ignored on resume** → the documented cost of one endpoint; the alternative (two endpoints) is what we
  are leaving. Consistent with the status router, where a `reason` is likewise ignored for non-Rejected targets.

## Open Questions

None — flag endpoint, optional reason, and the single merged command are all fixed.
