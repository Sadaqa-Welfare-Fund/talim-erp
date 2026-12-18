## Why

`partner_org` exists to gate partners for new projects — approval, MoU signature and due-diligence are
the core governance of the SRM domain, not incidental flags. The aggregate already holds the state and
thin methods (`ApproveForNewProjects`, `SignMou`, `SetDueDiligenceStatus`) but there is no way to drive
them over the API and no audit trail (who/when/why). This change exposes the governance actions with an
auditable contract, reusing the existing `srm:partners.manage` permission.

## What Changes

- Expose the governance actions under the existing `srm:partners.manage` permission — no new permission.
- Enrich the governance domain so each decision is auditable:
  - Approval: `ApprovedOnUtc`, `ApprovedByUserId`, `ApprovalReason` alongside `ApprovedForNewProjects`.
  - MoU: `MouSignedOnUtc`, `MouSignedByUserId` alongside `MouSigned`.
  - Due-diligence keeps its `DueDiligenceStatus` SmartEnum (no enrichment — the enum is the state).
- Each transition raises a domain event (`PartnerApprovedForNewProjects`, `PartnerApprovalRevoked`,
  `PartnerMouSigned`, `PartnerDueDiligenceChanged`) — realising the audit benefit the lifecycle
  convention promised.
- Add governance endpoints, each guarded and mapped to a single aggregate method:
  - `PUT  /api/partners/{id}/approval` — `{ approved, reason? }` → `srm:partners.manage`
  - `POST /api/partners/{id}/mou`      — sign (one-way latch) → `srm:partners.manage`
  - `PUT  /api/partners/{id}/due-diligence` — `{ status }` (target-state) → `srm:partners.manage`
- The actor (`*ByUserId`) is sourced from `ICurrentUserContext.LocalUserId`. It is **nullable now** (no
  User mirror yet — slices 5–6) and populates automatically once the mirror resolves the current user.
  No rework: the column and field are reserved now.
- **BREAKING** (contract): the partner read response gains `approvedOnUtc`, `approvedBy`, `approvalReason`,
  `mouSignedOnUtc`, `mouSignedBy`; consumers reading `PartnerResponse` see new fields.
- Scope is **backend only**. No frontend; these fields have no edit UI yet.

## Capabilities

### New Capabilities

<!-- none -->

### Modified Capabilities

- `partner-management`: add governance actions — an approval gate (approve/revoke), MoU signature and
  due-diligence transition, each via a dedicated `srm:partners.manage`-guarded endpoint that records an
  auditable actor/timestamp(/reason) and raises a domain event; and expose those audit fields on reads.

## Impact

- **API**: 3 new routes (`/{id}/approval`, `/{id}/mou`, `/{id}/due-diligence`), all under
  `srm:partners.manage`. `PartnerResponse`/`PartnerDto` gain audit fields.
- **Domain**: `Partner` gains audit fields on approval/MoU + enriched methods + four domain events; no
  change to the status state machine.
- **Migration**: additive, nullable columns (`ApprovedOnUtc`, `ApprovedByUserId`, `ApprovalReason`,
  `MouSignedOnUtc`, `MouSignedByUserId`).
- **Application**: new `Approve`/`RevokePartner`, `SignPartnerMou`, `SetPartnerDueDiligence` command
  feature folders; handlers inject `ICurrentUserContext`.
- **Authorization**: no new permission; all governance actions gated by the existing `srm:partners.manage`.
- **Dependency note**: actor id stays null until the Identity User mirror lands — a documented,
  no-rework seam, not a blocker.
