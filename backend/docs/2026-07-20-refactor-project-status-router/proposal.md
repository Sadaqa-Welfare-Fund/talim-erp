## Why

Two adjustments to the project status surface, driven by aligning to the app's real vocabulary and a preference
for a single status endpoint:
1. **Rename** two states to the legacy vocabulary the app uses — `Submitted → Proposal`, `Approved → Planned`.
   The machine's shape is unchanged; only two enum members are renamed.
2. **Collapse** the six per-transition endpoints into **one** status router — `PUT /api/projects/{id}/status`
   naming the target — matching Partner/Campaign, at the cost of carrying a bounded `reason` in the body (needed
   by the Rejected target only).

The guarded transitions on the aggregate stay; only the state names and the endpoint layer change. The activity
log keeps recording every action (now labelled with the new state names).

## What Changes

- **BREAKING** `ProjectStatus` members renamed: `Submitted → Proposal`, `Approved → Planned`. `Draft`,
  `InProgress`, `Completed`, `Rejected`, `Cancelled` unchanged. (Stored by name; dev DB recreated, no backfill.)
- **BREAKING** (API) Replace the six transition endpoints (`/submit`, `/approve`, `/reject`, `/start`,
  `/complete`, `/cancel`) with a single `PUT /api/projects/{id}/status` carrying `{ status, reason? }`. The handler
  routes the target status to the matching guarded transition. `reason` is **required only when the target is
  `Rejected`**; the actor comes from the current-user context.
- The activity log's action labels follow the new state vocabulary (`Proposal`, `Planned`, …); the event classes
  keep their names (a `ProjectSubmittedDomainEvent` still produces the `Proposal` state — the class names are
  action-based and left unchanged to avoid churn).
- No change to what the transitions do, to persistence shape, to the money context, or to the on-hold axis.

## Capabilities

### New Capabilities
<!-- none -->

### Modified Capabilities
- `project-lifecycle`: the state names change (`Proposal`, `Planned`); the endpoint shape becomes a single status
  router carrying an optional reason (required for `Rejected`).
- `project-api`: the six transition endpoints become one `PUT /{id}/status`.
- `project-activity-log`: action labels use the new state vocabulary.
- `catalogue-directory`: `projectStatus` reflects the renamed members.

## Impact

- **Domain**: `ProjectStatus` — rename two members. `Project` transition **methods keep their names**
  (`Submit`/`Approve`/…); only the target state they set is the renamed enum value.
- **Application**: delete the six per-transition command slices; add one `ChangeProjectStatusCommand
  (Id, Status, Reason?)` + handler routing target → transition (actor from `ICurrentUserContext`, `reason`
  required when target is `Rejected`) + validator. Activity descriptions/labels use the new vocab.
- **Api / Contracts**: delete the six endpoints + `ProjectTransitionReasonRequest`; add `ChangeProjectStatusEndpoint`
  (`PUT .../status`), `ChangeProjectStatusRequest { string Status, string? Reason }`, `ProjectApiRoutes.ChangeStatus`.
- **Memory**: update `status-model-by-aggregate-richness` — the endpoint axis now permits a **router that carries a
  bounded reason**; Project is the documented case (uniformity chosen over strict verb-per-transition).
- **Tests**: routing (each target → its transition; `Rejected` requires reason; illegal target rejected); renamed
  enum assertions; activity labels.

> Independent of the ongoing and on-hold changes; sequence it last so it rebases cleanly on their spec edits.
