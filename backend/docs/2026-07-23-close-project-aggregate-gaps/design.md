## Context

Three findings on one aggregate. Two are small and independent; the third has a consequence that changes
which fix is correct.

**The pause bug.** Two rules combine into a state the model does not describe:

```
spec: Pause is legal only in Proposal | Planned | InProgress
spec: Reject and Cancel remain allowed while paused        ← deliberate
code: neither clears IsPaused when terminalizing
code: Resume checks IsPaused, never Status

  Pause(Proposal) ──▶ IsPaused = true
  Reject()        ──▶ Status = Rejected, IsPaused still true
  Resume()        ──▶ passes, clears the audit, raises ProjectResumedDomainEvent
                      activity log: Paused → Rejected → Resumed
```

The spec's pause requirement is silent on both halves — what happens to the axis when a paused project is
terminalized, and what bounds `Resume`. The implementation resolved that silence permissively, which is how
it produced a state neither the spec nor a reader expects.

**The rejection actor.** `Reject(actorUserId, reason, nowUtc)` puts the actor on
`ProjectRejectedDomainEvent` and nothing reads it. The handler writes
`$"Project rejected: {n.Reason}"`, while the approval handler writes `"Project approved by {a}."`. So the
actor is not in a column, not in the log text, and not recoverable from anywhere.

**The unguarded goals.** `Create` guards ten of fourteen parameters. `targetQty` and `beneficiaryCount` are
two of the four it does not; the others are `sequenceInCampaign` and the optional strings, which have their
own reasons.

## Goals / Non-Goals

**Goals:**

- No read can present a terminal project as paused.
- A resume that would announce something untrue is refused rather than silent.
- Who rejected a project is answerable.
- The factory validates what it accepts.

**Non-Goals:**

- `RejectedByUserId` / `RejectedOnUtc` columns. See the decision below.
- Reworking how the activity log stores actors. It has no actor column at all — every handler that wants one
  interpolates a raw `Guid` into free text, which is not queryable for approvals either. Real, and much wider
  than this review.
- Revisiting whether aborting should be allowed while paused. The spec states it deliberately and it is not
  in question; the change makes its consequence explicit instead.

## Decisions

**Clear the pause axis on terminalize, and guard `Resume` — not one or the other.**
The review offered them as alternatives. Guarding `Resume` alone is worse than the bug: `IsPaused` is exposed
on `ProjectDto` and `ProjectListItemDto`, so a project rejected while paused would render as paused forever,
and the only mechanism that could clear it — `Resume` — would now be blocked. The visible lie has to be fixed
at the source, by ending the pause when the project ends.

With the axis cleared, `Resume`'s guard can never fire through the API. It is kept anyway: without it, the
only thing preventing a resume event on a terminal project is that `IsPaused` happens to be false, which is
an accidental guarantee. The guard states it.

**The `Resume` guard goes after the idempotent early-return, not before it.**
`Pause` guards first, then returns early if already paused — so pausing an already-paused terminal project
throws. Mirroring that order in `Resume` would make `resume` on a `Draft` project throw where it is currently
a 200 no-op, breaking the idempotency the spec promises for "flipping to the state already held". Asking to
un-pause something that is not paused should not be an error. The asymmetry is deliberate and the spec now
says so.

**Clear all four pause fields, not just the flag.**
Leaving `PauseReason` populated on a project reading `IsPaused: false` publishes a second confusing state
through the same DTOs. The spec already accepts this trade for `Resume` — the three audit fields are cleared
and "the permanent record lives in the activity log" — so terminalizing follows the same rule. The pause
event is still in the log, so "it was paused when we cancelled it" remains answerable.

**Fix the rejection actor in the log entry; do not add columns.**
The spec says `Reject` stamps a reason, and it does — the asymmetry the review noticed comes from `Cancel`
exceeding its own spec by persisting actor and time, not from `Reject` falling short. Adding
`RejectedByUserId`/`RejectedOnUtc` means a migration plus a spec change, and it is only worth it if
"projects rejected by X" is a query someone runs. Nothing asks for it today.

The audit hole is real regardless of columns, and the log entry closes it at zero schema cost, matching what
approval already does. If the query is wanted later, the columns are additive and this change does not block
them.

**Guard the goals with `Negative`, not `NegativeOrZero`.**
Copying the shape of the neighbouring `Guard.Against.NegativeOrZero(exchangeRateToBase)` would reject `0`,
which both `CreateProjectCommandValidator` and `UpdateProjectCommandValidator` accept. That would replace a
missing check with a validator/domain disagreement — the same class of defect as the length mismatches
elsewhere in this review, and a worse one, because it turns valid input into an exception. `null` stays valid
and distinct from zero.

## Risks / Trade-offs

- **Clearing the pause fields on terminalize loses "it was paused when cancelled" from the row** → It stays in
  the activity log as the original `Paused` entry, which is where the spec already places the permanent
  record. Accepted deliberately rather than incidentally.
- **A client resumes a terminalized project today and gets a 200; it will now get a 422** → Only if the
  project is still paused, which after this change cannot happen through the API. The path being removed is
  one that silently corrupted the audit trail.
- **Three findings in one change makes a mixed diff** → They are one aggregate's invariants and one file, and
  the pause fix spans two transitions plus `Resume`, so splitting it would produce a change that cannot be
  reviewed on its own. The goal guards are genuinely separable; they are folded in because they are four
  lines in the same file rather than because they belong together.
- **The `Negative` guard fires on a path no caller reaches** → Accepted. This is about the factory being
  internally consistent, not about a reachable defect, and the proposal says so rather than overselling it.

## Migration Plan

None. No schema change, no new column, no data to backfill. A project currently sitting terminal-and-paused
in a database would keep `IsPaused: true` until something writes it — worth checking whether any such row
exists, which task 5.4 does.

## Open Questions

- Whether rejection audit should become queryable — columns and a spec change — depends on whether anyone
  asks "which projects did X reject". Left to the reviewer, since the question is theirs.
- The activity log's lack of an actor column affects every aggregate. Worth raising on its own once this PR
  is closed.
