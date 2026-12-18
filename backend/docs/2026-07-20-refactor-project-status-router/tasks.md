## 1. Domain

- [x] 1.1 `ProjectStatus`: rename members `Submitted → Proposal`, `Approved → Planned` (keep values/order sensible). `Draft`, `InProgress`, `Completed`, `Rejected`, `Cancelled` unchanged.
- [x] 1.2 `Project` transitions: keep method names (`Submit`/`Approve`/…); they now set `ProjectStatus.Proposal`/`ProjectStatus.Planned`. Event classes unchanged.

## 2. Application — collapse to a router

- [x] 2.1 Delete the six per-transition command slices (`SubmitProject`, `ApproveProject`, `RejectProject`, `StartProject`, `CompleteProject`, `CancelProject`).
- [x] 2.2 Add `ChangeProjectStatusCommand(Guid Id, string Status, string? Reason)` + validator (status required; reason required when status == `Rejected`).
- [x] 2.3 Add `ChangeProjectStatusCommandHandler`: load (`NotFound`); resolve target `ProjectStatus`; route → `Submit`/`Approve`/`Start`/`Complete`/`Reject`/`Cancel` (actor from `ICurrentUserContext`, `nowUtc` from `TimeProvider`); reject `Draft`/unknown as `Result.Invalid`; update; resolve names; return DTO.
- [x] 2.4 Activity handlers: action labels use the new vocab (`Proposal`, `Planned`, …); event handler classes unchanged.

## 3. Api / Contracts

- [x] 3.1 Delete the six transition endpoints + `ProjectTransitionReasonRequest`; remove the six route constants.
- [x] 3.2 Add `ProjectApiRoutes.ChangeStatus` = `{Base}/{{id}}/status`; `ChangeProjectStatusRequest { string Status, string? Reason }`.
- [x] 3.3 Add `ChangeProjectStatusEndpoint` — `PUT .../status`, `Policies(srm:projects.manage)`, maps route id + body, returns `ProjectResponse`.

## 4. Catalogue directory

- [x] 4.1 No code change — `projectStatus` sources from the SmartEnum, so the renamed members flow through automatically. Confirm the directory returns `Proposal`/`Planned`.

## 5. Memory

- [x] 5.1 Update `status-model-by-aggregate-richness`: the endpoint axis permits a **router carrying a bounded reason**; Project is the documented case (uniformity over strict verb-per-transition); Partner approval stays command-per-transition.

## 6. Tests

- [x] 6.1 Domain: renamed enum members; transitions still legal/illegal as before with the new state names.
- [x] 6.2 Application: `ChangeProjectStatus` routing (each target → its transition; `Rejected` requires reason; `Draft`/unknown → Invalid; illegal move → bad request); activity labels use the new vocab.

## 7. Verify

- [x] 7.1 `dotnet build Talim.Erp.slnx` — 0 warnings, 0 errors.
- [x] 7.2 `dotnet test` — SRM domain + application unit + architecture green (integration where Docker is available).
