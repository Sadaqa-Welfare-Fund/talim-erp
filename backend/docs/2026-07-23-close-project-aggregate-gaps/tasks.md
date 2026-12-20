## 1. End the pause when the project ends

- [x] 1.1 `Project.Reject` — clear `IsPaused`, `PauseReason`, `PausedByUserId` and `PausedOnUtc` as part of
      terminalizing, after the status guard so a refused rejection changes nothing
- [x] 1.2 `Project.Cancel` — the same, in the same place relative to its guard
- [x] 1.3 Factor the clearing into one private helper rather than repeating four assignments twice, so a
      fifth pause field added later cannot be cleared in one transition and forgotten in the other
- [x] 1.4 Do **not** raise a resume event from either — the project was not resumed, it ended; the terminal
      event is the one that describes what happened

## 2. Bound Resume

- [x] 2.1 `Project.Resume` — add the live-phase guard (`Proposal`, `Planned`, `InProgress`) matching `Pause`
- [x] 2.2 Place it **after** the existing `if (!IsPaused) return;`, so resuming a not-paused project stays an
      idempotent no-op at any status and only a real resume can be refused
- [x] 2.3 Use the same `BusinessRuleViolationException` wording shape as `Pause`, so the two read as a pair

## 3. Record who rejected

- [x] 3.1 `ProjectRejectedDomainEventHandler` — include the actor in the description, following
      `ProjectApprovedDomainEventHandler`'s `"Project approved by {a}."` pattern
- [x] 3.2 Handle the null actor without emitting a malformed string — approval already branches on
      `n.ApprovedByUserId is { } a`; match it
- [x] 3.3 Check the composed description against `ProjectActivityLog.MaxDescriptionLength` (500): reason is
      bounded at 1000 by `Project.MaxReasonLength`, so reason plus attribution can exceed it. Confirm how
      `ProjectActivityLog.Create` handles the overflow — its doc comment says the factory truncates — and
      that the truncation cannot cut the attribution off the end
- [x] 3.4 `Project.cs` transition-table comment — `Reject` stamps the reason, not "reason + actor"

## 4. Guard the delivery goals

- [x] 4.1 `Project.Create` — refuse a negative `targetQty` or `beneficiaryCount`
- [x] 4.2 `Project.SetDetails` — the same two
- [x] 4.3 Use `Negative`, not `NegativeOrZero`: both validators accept `0`, and a stricter domain would
      reject input the app layer publishes as valid
- [x] 4.4 Confirm whether `Guard.Against.Negative` has an `int?` overload in the Ardalis version in use; if
      not, write the null check explicitly rather than forcing a non-null value through

## 5. Prove it

- [x] 5.1 Domain tests: rejecting and cancelling a paused project leaves it unpaused with the audit cleared;
      the terminal status and reason are still set
- [x] 5.2 Domain tests: `Resume` on a project that is not paused is a no-op at every status including
      terminal — this is the idempotency the guard must not break
- [x] 5.3 Domain test: `Resume` on a project that is terminal **and** paused throws. Construct that state
      directly rather than through the transitions, since after task 1 it is unreachable through them — the
      guard exists for the case the transitions stop producing
- [ ] 5.4 Check whether any row in a real database is currently terminal and paused; the change does not
      backfill, so an existing row would keep its stale flag
- [x] 5.5 Domain tests for the goal guards: negative refused at create and on edit, zero accepted, null
      accepted and distinguishable from zero
- [x] 5.6 Verify the new tests fail without each change — remove the clearing, watch 5.1 go red; remove a
      guard, watch 5.5 go red; restore
- [x] 5.7 Confirm the existing pause/resume and lifecycle tests still pass, and read any that assert the old
      permissive behaviour rather than assuming none do
- [x] 5.8 `dotnet build` and the full test suite
- [x] 5.9 `openspec validate close-project-aggregate-gaps --strict`

## 6. Close the loop

- [ ] 6.1 Reply on all three PR threads
- [ ] 6.2 Ask the reviewer whether rejection audit should become queryable — `RejectedByUserId` /
      `RejectedOnUtc` plus a spec change and a migration — now that the log entry closes the audit hole but
      not the query
- [ ] 6.3 Raise the activity log's missing actor column as its own change: every handler that wants an actor
      interpolates a raw `Guid` into free text, so no aggregate's actor is queryable
- [ ] 6.4 Run `/opsx:archive close-project-aggregate-gaps` once the threads are resolved
