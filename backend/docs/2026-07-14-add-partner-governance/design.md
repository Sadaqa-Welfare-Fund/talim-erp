## Context

`Partner` already carries `ApprovedForNewProjects`, `MouSigned`, `DueDiligenceStatus` and thin methods
(`ApproveForNewProjects()`, `RevokeApprovalForNewProjects()`, `SignMou()`, `SetDueDiligenceStatus(status)`)
but none are reachable over the API and none record who/when/why. `SrmPermissions` has only `Read` and
`Manage`. Audit columns (`CreatedBy`/`LastModifiedBy`) are stamped centrally from
`ICurrentUserProvider`; the resolved local user id is held per-request in `ICurrentUserContext.LocalUserId`
(scoped), which returns null until the Identity User mirror lands (design doc §7, slices 5–6). The
`add-partner-update` change deliberately excluded these fields from the profile PUT — this change owns them.

## Goals / Non-Goals

**Goals:**
- Expose approval, MoU and due-diligence as guarded, auditable actions, each mapped to one aggregate method.
- Reuse the existing `srm:partners.manage` permission — no new permission key.
- Record actor/timestamp(/reason) and raise a domain event per transition.

**Non-Goals:**
- The Identity User mirror — actor id stays a nullable seam, populated later with no rework.
- Frontend / edit UI for governance.
- Enriching due-diligence beyond its SmartEnum (the enum is the state).
- Changing the status state machine or the profile update.

## Decisions

### 1. All governance actions reuse `srm:partners.manage` — no new permission

Approve/revoke, MoU sign and due-diligence are all gated by the existing `srm:partners.manage`. Whoever
manages a partner may also approve it; the SRM authorization surface stays at `access` / `read` / `manage`.

- **Alternative — a dedicated `srm:partners.approve` (maker-checker / four-eyes)**: considered and
  rejected by product decision — the added permission is not wanted now. If separation of duties on the
  approval gate is later required, the endpoint policy is a one-line change plus the new permission key.

### 2. Approval and MoU become auditable; due-diligence stays thin (D2)

New nullable fields — `ApprovedOnUtc`, `ApprovedByUserId`, `ApprovalReason`, `MouSignedOnUtc`,
`MouSignedByUserId` — with enriched methods `ApproveForNewProjects(nowUtc, byUserId, reason)`,
`RevokeApprovalForNewProjects(nowUtc, byUserId, reason)`, `SignMou(nowUtc, byUserId)`. `ApprovedByUserId`
is a first-class field (not `LastModifiedBy`, which every profile edit overwrites) so the approver is
pinned at approval time. Due-diligence keeps `SetDueDiligenceStatus(status)`.

### 3. Actor sourced from `ICurrentUserContext.LocalUserId`, nullable now

Handlers inject `ICurrentUserContext` and pass `LocalUserId` to the aggregate method (the aggregate stays
DI-free). Today it is null (no User mirror), so `*ByUserId` persists null; when the mirror resolves the
current user at the request boundary, the same seam fills it. Timestamp comes from `TimeProvider`, reason
from the request.

- **Alternative — block on the User mirror**: rejected — the design doc scopes the mirror to slices 5–6
  and states partner slices tolerate a null local user.

### 4. Domain events per transition

`PartnerApprovedForNewProjectsDomainEvent`, `PartnerApprovalRevokedDomainEvent`,
`PartnerMouSignedDomainEvent`, `PartnerDueDiligenceChangedDomainEvent`. This realises the audit trail the
lifecycle convention promised (today only `Create` raises an event).

### 5. Endpoint shapes match the field's nature, staying close to house style

- `PUT  /{id}/due-diligence` `{ status }` — target-state, identical idiom to the existing
  `PUT /{id}/status`.
- `PUT  /{id}/approval` `{ approved, reason? }` — target-state boolean gate; the handler routes to
  `ApproveForNewProjects`/`RevokeApprovalForNewProjects`. Reversible, so target-state fits.
- `POST /{id}/mou` — a one-way latch (no un-sign), so a POST action rather than a PUT target-state.

All return `200 Ok<PartnerResponse>` (mirrors the status/update endpoints), `400` validation, `404` not
found, `403` on missing permission.

## Risks / Trade-offs

- **Null actor until the User mirror** → approvals persist `approvedByUserId = null` for now. Documented,
  reserved column; no rework when the mirror lands. Accepted.
- **New read fields on `PartnerResponse`** (contract growth) → additive and nullable; existing consumers
  ignore unknown fields. Flagged BREAKING in the proposal for visibility.
- **Re-signing an already-signed MoU / re-approving** → the handlers treat a repeat as idempotent (record
  the latest actor/timestamp) rather than erroring; simplest and harmless. Revisit if a business rule
  demands rejection.
- **Approval `reason` optional** → kept optional to avoid forcing a value the UI cannot yet supply;
  tighten later if governance requires justification.

## Migration Plan

- Additive EF migration adding the five nullable columns to the partner table. No backfill (all null).
- Deploy is forward-only; rollback drops the columns (no data dependency).

## Open Questions

- Should `approvalReason` become required once a governance UI exists? Deferred until there is a consumer.
- Does due-diligence deserve its own `partners.review` permission later? Out of scope; `manage` for now.
