## Why

A partner is born `Draft` and there is currently no way to change its status — the `Partner` aggregate has no transition methods and there is no status endpoint. The lifecycle (`Draft → Active → Suspended → Archived`) is modelled in the enum but unreachable. Following the sadaqa pattern (status is set to Draft on create and changed only through a separate, guarded `ChangeAssetStatus` endpoint), we add guarded transitions and a dedicated status endpoint for partners.

## What Changes

- Add guarded transition methods to the `Partner` aggregate: `Activate()`, `Suspend()`, `Archive()`, `Restore()`. Each validates the current `Status` and rejects an illegal transition (invalid-result / domain exception), so the state machine is enforced in the domain.
- Add a dedicated **status** endpoint: `PUT /api/partners/{id}/status` taking `{ status }` (the target `PartnerStatus` name), policy `srm:partners.manage`. It loads the partner, applies the matching transition, and returns the updated `PartnerResponse` (or a validation problem for an illegal transition / unknown status).
- Status stays **out of create and update** — `CreatePartnerRequest` is unchanged (still born Draft), and any future update endpoint excludes status. This endpoint is the only way status changes.

## Capabilities

### New Capabilities
<!-- none -->

### Modified Capabilities
- `partner-management`: adds a partner status-transition requirement (a guarded lifecycle plus the dedicated status endpoint) alongside the existing create/get/list.

## Impact

- **Backend (SRM) only.** New domain methods on `Partner`; a `ChangeStatus`/status command + handler + validator; a `ChangePartnerStatusEndpoint`; a `PartnerApiRoutes.ChangeStatus` route constant. Consumes the existing `PartnerStatus` SmartEnum.
- **Transition rules (guards):** `Activate`: Draft|Suspended → Active; `Suspend`: Active → Suspended; `Archive`: Draft|Active|Suspended → Archived; `Restore`: Archived → Active. An illegal transition returns a validation problem; an unknown status name returns a validation problem.
- **Frontend (later, separate):** the detail page's Archive scaffold (and future Activate/Suspend) call this endpoint → toast + refetch; the status chip stays read-only; create/edit forms never expose status.
- **Out of scope:** the general partner **update** endpoint (PUT full-replace) — a separate change; business-precondition guards beyond status (e.g. requiring due-diligence Approved before Activate) — can be layered later; audit/event emission for transitions.
