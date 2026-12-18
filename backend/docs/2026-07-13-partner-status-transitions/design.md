## Context

`Partner` (Services/Talim.Erp.Srm/Domain/Aggregates) is born `PartnerStatus.Draft` via `PartnerAggregate.Create` and exposes only `SetDueDiligenceStatus`, `ApproveForNewProjects`, `SetPrimaryContact` — no `Status` transition. The API has `List`/`Get`/`Create` endpoints (FastEndpoints + Mediator + Ardalis.Result, gated by `PermissionPolicy.For(SrmPermissions.Partners.*)`); routes live in `PartnerApiRoutes`. The reference pattern is sadaqa: `Asset.Create()` also forces Draft, transition methods guard on the current status, and a separate `ChangeAssetStatusEndpoint` (PUT, request `{ Status }`) is the only status surface. `PartnerStatus` = `Draft | Active | Suspended | Archived`.

## Goals / Non-Goals

**Goals:**
- Enforce a partner status state machine in the domain (guarded transitions).
- Expose a single, dedicated status endpoint mirroring sadaqa's `ChangeAssetStatus`.
- Keep status out of create/update entirely.

**Non-Goals:**
- The general update (PUT full-replace) endpoint — separate change.
- Business preconditions beyond status (e.g. Activate requires due-diligence Approved) — layerable later.
- Transition audit/events; per-transition reason capture (can be added).

## Decisions

**Guarded transition methods on the aggregate — the state machine lives in the domain.**
Add `Activate()`, `Suspend()`, `Archive()`, `Restore()` to `Partner`. Each checks the current `Status` and throws a domain/validation error for an illegal transition, so the machine can't be bypassed by any caller. Mirrors sadaqa's `Asset` guard style (`if (Status != …) <reject>; Status = …`).

**Transition table.**
```
Activate : Draft | Suspended → Active
Suspend  : Active            → Suspended
Archive  : Draft | Active | Suspended → Archived
Restore  : Archived          → Active
```
Any other current→target pairing is illegal. Chosen as the minimal sensible lifecycle; `Restore` returns to `Active` (not the pre-archive state) for simplicity.

**One status endpoint, target-status request — not verb-per-transition.**
`PUT /api/partners/{id}/status` with `{ status }` (the target `PartnerStatus` name). The handler resolves the target via `SmartEnum.TryFromName` (unknown → validation problem), maps it to the matching transition method, and lets the aggregate's guard enforce legality (illegal → validation problem). Chosen over `POST /activate|/suspend|/archive` to mirror sadaqa's single `ChangeAssetStatus` and keep the surface small. Policy `srm:partners.manage`.

**Command/handler/validator shape mirrors CreatePartner.**
A `ChangePartnerStatusCommand(Id, Status)` → handler loads the partner (`NotFound` → 404), validates the status name, invokes the transition, saves, returns the updated `PartnerResponse`. Illegal transition and unknown status both surface as `Result.Invalid` → `ValidationProblem`, matching the existing 400 contract.

**Status excluded from create and update.**
`CreatePartnerRequest` is untouched (born Draft). The future update endpoint's request will exclude status. This endpoint is the sole mutator of `Status`.

## Risks / Trade-offs

- **Single endpoint vs explicit verbs** → `{ status }` is terser but less self-documenting than `/activate`; the guard makes illegal targets safe either way. Reversible if verbs are preferred later.
- **Restore → Active (not previous state)** → a Suspended-then-Archived partner restored lands in Active, not Suspended. Simpler; revisit if the pre-archive state must be preserved.
- **No business-precondition guards yet** → Activate doesn't require due-diligence/approval; that's a deliberate baseline (sadaqa guards on status only). Can be tightened without changing the endpoint.
- **Concurrent transitions** → last-write-wins on `Status` (no version/ETag), consistent with the rest of the SRM write surface.
