## Why

The partner edit screen (`/partners/[id]/edit`) already exists but its Save action is
permanently disabled "until a backend update endpoint exists" — there is no way to persist
changes to a partner. Create, Get, List and status transitions exist; a full-replace update of
the editable profile is the missing write operation that unblocks the edit form.

## What Changes

- Add `PUT /api/partners/{id}` that replaces a partner's **editable profile** in full: name,
  website, email, phone, address, partner type, risk level, recommendation summary, the program-area
  lists (`recommendedFor`, `cautionFor`, `avoidFor`), countries, languages, program areas, red flags
  and bank accounts.
- The update SHALL NOT touch the **lifecycle / governance** fields — `status`, `dueDiligenceStatus`,
  `mouSigned`, `approvedForNewProjects`, `primaryContactId` — which keep their dedicated guarded
  channels (status via `PUT /api/partners/{id}/status`; the rest unchanged by this change).
- Add a `Partner.Update(profile)` aggregate method (full-replace of the profile cluster, re-running
  the "one official bank account" invariant) plus `Rename`, mirroring `Create`.
- Add the `UpdatePartner` command / handler / validator, the `UpdatePartnerRequest` contract and the
  `UpdatePartnerEndpoint`, gated by `srm:partners.manage`.
- Validation mirrors create (format, catalogue membership, address completeness); the error contract
  is unchanged (`400` validation problem, `404` when the partner is absent, `200` with the updated
  partner on success).
- Scope is **backend only**. Enabling the frontend Save is a separate follow-up change.

## Capabilities

### New Capabilities

<!-- none -->

### Modified Capabilities

- `partner-management`: add an **Update partner** requirement — a full-replace update of the editable
  profile via `PUT /api/partners/{id}` that leaves status and the governance/assessment-gate fields
  untouched.

## Impact

- **API**: new route `PUT /api/partners/{id}` (contract `UpdatePartnerRequest` → `PartnerResponse`).
  `PartnerApiRoutes` gains an `Update` constant.
- **Domain**: `Partner` aggregate gains `Update(PartnerProfile)`; no new persisted fields, so **no
  migration**.
- **Application**: new `UpdatePartner` feature folder (command/handler/validator) mirroring
  `CreatePartner`; reuses `PartnerProfile`, `PartnerMappers` and the `DomainExceptionBehavior` pipeline.
- **Authorization**: reuses `srm:partners.manage`; no new permission.
- **Frontend**: unblocks the existing edit form (Save wiring done in a follow-up change).
- **Known debt (out of scope)**: no optimistic-concurrency control — concurrent edits last-write-wins,
  as elsewhere in the codebase.
