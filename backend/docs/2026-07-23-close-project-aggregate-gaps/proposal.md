## Why

Three review findings on `Project.cs`, bundled because they are one aggregate's invariants and one of them
cannot be fixed in isolation.

**The pause axis survives terminalization.** `Pause` is bounded to live phases, but `Reject` and `Cancel` are
deliberately allowed while paused and neither clears `IsPaused`. `Resume` checks only `IsPaused`, never the
status. So a paused project that is rejected can be resumed: the pause audit is cleared and
`ProjectResumedDomainEvent` is raised on a terminal project, producing an activity log reading
Paused → Rejected → Resumed. `IsPaused` is exposed on both `ProjectDto` and `ProjectListItemDto`, so a
terminal project also renders as paused until someone triggers that bug.

**`Reject` accepts an actor and drops it.** It takes `actorUserId`, puts it on the domain event, and nothing
persists it — no column, and unlike `ProjectApprovedDomainEventHandler`, the rejection log entry does not
name the actor either. Who rejected a project is unanswerable anywhere in the system. The comment above the
transition table claims `Reject` "stamps reason + actor"; it stamps only the reason.

**Two numeric inputs are unguarded.** `Create` validates ten of its fourteen parameters, including
`Guard.Against.NegativeOrZero(exchangeRateToBase)`, but accepts any `targetQty` and `beneficiaryCount`.
`SetDetails` does the same. Both are bounded by the app-layer validators today, so this is about the
factory's internal consistency rather than a reachable defect.

## What Changes

- `Reject` and `Cancel` clear the pause axis — `IsPaused`, `PauseReason`, `PausedByUserId`, `PausedOnUtc` —
  when they terminalize a project. A terminal project is never paused, so no read model can show it as such.
- `Resume` gains a live-phase guard, placed **after** its idempotent `if (!IsPaused) return;`, so resuming a
  project that is not paused stays a silent no-op while an actual resume on a terminal project is a
  business-rule violation rather than a silent event.
- `ProjectRejectedDomainEventHandler` names the actor in its log entry, matching
  `ProjectApprovedDomainEventHandler`'s `"Project approved by {a}."`, so a rejection's actor is recorded
  somewhere.
- Correct the transition-table comment: `Reject` stamps the reason, not the actor.
- `Create` and `SetDetails` reject a negative `targetQty` or `beneficiaryCount`. The guard is `Negative`,
  **not** `NegativeOrZero` like the neighbouring exchange rate: both validators accept `0`, and a stricter
  domain would reject input the app layer publishes as valid. Null stays valid — an absent goal is not a
  zero goal.

Deliberately excluded: `RejectedByUserId`/`RejectedOnUtc` columns. The spec states `Reject` stamps a reason,
and it does — it is `Cancel` that exceeded the spec by persisting actor and time. Adding the columns means a
migration and a spec change to make rejection audit queryable, which is a product decision about whether
"projects rejected by X" is a question anyone asks. The log-entry fix closes the audit hole at zero schema
cost; the columns can follow if the query is wanted. Also excluded: `sequenceInCampaign`, the fourth
unguarded number, which comes from an atomic sequence upsert and is never caller-supplied.

## Capabilities

### Modified Capabilities

- `project-lifecycle`: the pause requirement states that `Pause` is bounded to live phases and that
  `Reject`/`Cancel` remain allowed while paused, but says nothing about what becomes of the pause axis when
  a paused project is terminalized, nor what bounds `Resume`. That silence is what the implementation
  resolved permissively. The requirement gains both statements.

### New Capabilities

None.

## Impact

- `Domain/Projects/Aggregates/Project.cs` — pause clearing in two transitions, a guard in `Resume`, two
  guards each in `Create` and `SetDetails`, one comment correction.
- `Application/Features/Projects/Events/ProjectLifecycleDomainEventHandlers.cs` — one log description.
- API behaviour: resuming a terminalized project changes from a silent success to a 422. A project that is
  rejected or cancelled while paused now reads `IsPaused: false` with the pause fields cleared, where it
  previously kept them. A negative delivery goal reaching the aggregate throws instead of persisting —
  unreachable through the API, since both validators already reject it.
- No migration, no schema change, no new column.
- The pause audit that survived terminalization is no longer on the row. It remains in the activity log,
  which is where the spec already says the permanent record lives.
