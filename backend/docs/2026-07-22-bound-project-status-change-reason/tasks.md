## 1. Declare the bound once

- [x] 1.1 `Domain/Projects/Aggregates/Project.cs` — `public const int MaxReasonLength = 1000;`,
      documented to say it covers all three reasons and why they share a width, following
      `Partner.MaxWebsiteLength` and `ProjectActivityLog.MaxDescriptionLength`

## 2. Point the mapping and the write surfaces at it

- [x] 2.1 `Infrastructure/Persistence/Configurations/ProjectConfiguration.cs` — `PauseReason`,
      `RejectionReason` and `CancellationReason` read the constant
- [x] 2.2 `ChangeProjectStatusCommandValidator` — bound `Reason` by the constant, as its own rule with
      **no** `When` on the target status, so the cancellation path is covered too
- [x] 2.3 `SetProjectPauseCommandValidator` — literal becomes the constant; drop its redundant
      `When(c => c.Reason is not null)` only if `MaximumLength` is confirmed to pass null, otherwise
      leave it and note why
- [x] 2.4 Grep the project feature and configuration for a remaining `1000` on a reason

## 3. Cover the boundary

- [x] 3.1 Add tests beside the existing project validator tests in
      `tests/Talim.Erp.Srm.Application.UnitTests/`: a reason of exactly `Project.MaxReasonLength` is
      accepted and one character over is rejected, asserted against `ChangeProjectStatusCommandValidator`
- [x] 3.2 Assert both paths: target `Rejected` (reason required) and target `Cancelled` (reason
      optional) — the second is the one a `When` on status would have missed
- [x] 3.3 Assert a null reason on the cancellation path still passes, so the added rule did not turn an
      optional field into a required one
- [x] 3.4 Verify the new tests fail without the rule — remove it, watch them go red, restore

## 4. Verify

- [x] 4.1 `dotnet build` the backend solution — no new warnings
- [x] 4.2 Confirm no migration is needed: run the EF pending-model-changes check against the SRM context
      and expect no model diff
- [x] 4.3 `dotnet test` the SRM projects and `Architecture.Tests`
- [x] 4.4 Confirm the existing pause-validator tests still pass untouched — task 2.3 edits that file for
      consistency, not behaviour, and that claim needs evidence
- [x] 4.5 `openspec validate bound-project-status-change-reason --strict`

## 5. Close the loop

- [ ] 5.1 Reply on the PR thread: confirm the finding, state that the one field reaches two columns so
      the rule cannot be conditioned on the target status, and report the sweep showing this is the last
      unbounded capped column in SRM
- [ ] 5.2 Decide separately whether the capped-column allowlist fitness test is worth its own change —
      the current debt is zero, so it guards the future rather than the present
- [ ] 5.3 Raise the global exception handler as its own change. Four review threads in this PR have now
      resolved to "an input mistake reaches the client as a 500", and every one of them fixed the input
      rather than the reporting
- [ ] 5.4 Run `/opsx:archive bound-project-status-change-reason` once the PR thread is resolved
