## Why

A partner today can be created almost empty (`{ "name": "..." }`) — contact, type and address are all
optional. For an SRM whose core entity is a real organization you transact with, that is too loose: a
partner should carry its identifying core (type, email, phone, address) from the moment it exists. Two
related adjustments ride along: the initial status should be a create-time choice (draft vs active), and
two free-text columns need a bounded length to satisfy the EF performance analyzer.

## What Changes

- **Required core fields** — `partnerType`, `email`, `phone` and `address` become **mandatory** on the
  `Partner` aggregate (non-nullable) and at create. `website`, `riskLevel`, `recommendationSummary`, the
  program-area/country/language lists, bank accounts and the governance fields stay optional.
- **Status chosen at create** — the create request accepts an **optional** `status`, defaulting to
  `Draft`, constrained to `{ Draft, Active }`. Any other value is rejected. Post-birth status changes
  still go only through the guarded transition endpoint; **update still never touches status**. This
  refines the born-fixed-Draft convention to born-chosen-{Draft|Active}.
- **Bounded free-text** — `recommendationSummary` and `approvalReason` gain a max length
  (`RecommendationSummary` 2000, `ApprovalReason` 1000) in both the EF mapping and the validators,
  clearing the "unlimited string length" analyzer warning.
- **Migrations reset (dev)** — delete the existing SRM migrations (`InitialCreate`, `AddPartnerGovernance`)
  and the model snapshot, regenerate a single fresh `InitialCreate` from the new model, and recreate the
  dev database. Dev-only, no data, single-developer — no other environment is affected.
- **BREAKING** (create contract): `POST /api/partners` now rejects a body missing `partnerType`, `email`,
  `phone` or a complete `address`; the previous minimal body `{ "name": "..." }` no longer validates.

## Capabilities

### New Capabilities

<!-- none -->

### Modified Capabilities

- `partner-management`: make `partnerType`, `email`, `phone` and `address` required on create; accept an
  optional create-time `status` (default `Draft`, limited to `Draft`/`Active`); bound the two free-text
  fields' length.

## Impact

- **Domain**: `Partner` — four properties become non-nullable; `Create` takes an `initialStatus` and
  guards it ∈ `{Draft, Active}` and guards the required profile fields non-null. `PartnerProfile`'s four
  core fields become non-nullable.
- **Application**: `CreatePartnerCommand`/handler gain `status`; `ToProfile` drops the null branches for
  the now-required fields; Create + Update validators require email/phone/type/address and cap the
  free-text lengths.
- **Contracts/API**: `CreatePartnerRequest` gains optional `status`; `POST /api/partners` minimal body
  changes; `backend/docs/API.md` updated.
- **Persistence**: EF marks the four columns `IsRequired()`, the address owned type required, and the two
  free-text columns `HasMaxLength` (dropping `text`). **Schema changes** → migration reset.
- **Migrations**: SRM migrations deleted and regenerated as one `InitialCreate`; dev DB dropped/recreated.
  Absorbs the governance columns (the `add-partner-governance` migration is folded in).
- **Tests**: every partner test that used an empty/minimal `PartnerProfile` needs a valid full profile
  (introduce a shared `ValidProfile()` helper); status-birth tests parameterised.
- **Supersedes**: the archived `add-partner-update` "omitted editable field is cleared" scenario no longer
  holds for `email`/`address` (they are required and cannot be cleared) — noted in design.
