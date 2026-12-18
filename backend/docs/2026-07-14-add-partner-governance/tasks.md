## 1. Domain

- [x] 1.1 Add nullable audit fields to `Partner`: `ApprovedOnUtc`, `ApprovedByUserId`, `ApprovalReason`, `MouSignedOnUtc`, `MouSignedByUserId` (private setters)
- [x] 1.2 Enrich `ApproveForNewProjects(DateTimeOffset nowUtc, Guid? byUserId, string? reason)` and `RevokeApprovalForNewProjects(...)` — set gate + audit fields, register `PartnerApprovedForNewProjectsDomainEvent` / `PartnerApprovalRevokedDomainEvent`
- [x] 1.3 Enrich `SignMou(DateTimeOffset nowUtc, Guid? byUserId)` — set `MouSigned` + audit, register `PartnerMouSignedDomainEvent` (idempotent re-sign records latest)
- [x] 1.4 `SetDueDiligenceStatus(status, nowUtc)` registers `PartnerDueDiligenceChangedDomainEvent`
- [x] 1.5 Add the four domain events under `Domain/Partners/Events`
- [x] 1.6 Domain unit tests (PartnerGovernanceTests): approve/revoke set gate + audit + event, MoU sign records + event, due-diligence change + event, null actor tolerated. Existing tests updated to the enriched signatures.

## 2. Application (governance commands)

- [x] 2.1 `SetPartnerApprovalCommand(Guid Id, bool Approved, string? Reason)` + validator + handler (routes approve/revoke, `TimeProvider` + `ICurrentUserContext.LocalUserId`)
- [x] 2.2 `SignPartnerMouCommand(Guid Id)` + handler
- [x] 2.3 `SetPartnerDueDiligenceCommand(Guid Id, string Status)` + validator (known `DueDiligenceStatus`) + handler
- [x] 2.4 Extend `PartnerMappers.ToDto` + `PartnerDto` with the governance audit fields
- [x] 2.5 Application unit tests (PartnerGovernanceHandlerTests): approve/revoke happy + not-found, MoU sign, due-diligence set + unknown-status validation
- [x] 2.6 Add the four domain-event handlers (Mediator requires a handler per notification) — log-only, mirroring `PartnerCreatedDomainEventHandler`

## 3. Contracts & API

- [x] 3.1 No new permission — governance actions reuse the existing `srm:partners.manage` (SRM perms stay `access`/`read`/`manage`)
- [x] 3.2 Add routes `PartnerApiRoutes.Approval`, `.Mou`, `.DueDiligence`
- [x] 3.3 Add request contracts `SetPartnerApprovalRequest { approved, reason? }`, `SetPartnerDueDiligenceRequest { status }` (MoU sign has no body)
- [x] 3.4 Add `SetPartnerApprovalEndpoint` (`PUT /{id}/approval`), `SignPartnerMouEndpoint` (`POST /{id}/mou`), `SetPartnerDueDiligenceEndpoint` (`PUT /{id}/due-diligence`) — all `srm:partners.manage`
- [x] 3.5 Add the governance audit fields to `PartnerResponse` + `PartnerMappers.ToResponse`

## 4. Persistence & Migration

- [x] 4.1 Map the new columns in the partner EF configuration (nullable; `ApprovalReason` as text)
- [x] 4.2 Generate the additive EF migration `20260714014808_AddPartnerGovernance` (five nullable columns via `AddColumn`, `DropColumn` on rollback, no backfill)
- [x] 4.3 Infrastructure integration test (PartnerGovernancePersistenceTests): approve/MoU/due-diligence round-trip asserts gate + `approvedOnUtc` + reason + actor persist. Compiles; runs under Docker.

## 5. Verification

- [x] 5.1 domain (42) + application (28) + architecture (15) tests pass; Srm project, integration project and ApiGateway host build clean (4 Mediator errors surfaced → fixed by adding event handlers, see 2.6)
- [x] 5.2 Updated `backend/docs/API.md` — added endpoints #11–13 (all `srm:partners.manage`); contacts sections left untouched (appended at the end rather than renumbering them)
- [ ] 5.3 Verify end-to-end against the running API — NOT run here: requires the Aspire stack (Postgres + Keycloak) live. Left for you to drive.
