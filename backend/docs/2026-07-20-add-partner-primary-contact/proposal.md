## Why

`Partner.SetPrimaryContact(Guid?)` exists on the aggregate but is wired to nothing — no command, no endpoint, no
request field. `PrimaryContactId` reads back in the DTO but can never be set through the API (only a domain unit
test calls the method). This finishes the half-built feature: a dedicated endpoint to choose a partner's primary
contact, following the Partner "act" pattern (approval / MoU / compliance each have their own endpoint), with a
guard that the contact belongs to the partner and an activity-log entry for the change.

## What Changes

- **NEW** `PUT /api/partners/{id}/primary-contact` carrying `{ contactId? }`, gated by `srm:partners.manage`,
  returning the whole partner. A supplied `contactId` sets the primary (after the ownership rule); a **null**
  `contactId` **clears** it.
- **Ownership rule (auto-adopt, reject-foreign)** when a contact id is supplied:
  - contact's `PartnerId` is **null** → the contact is **adopted**: linked to this partner **and** made primary
    (one call does both);
  - contact's `PartnerId` **is this partner** → just made primary;
  - contact's `PartnerId` is **another partner** → rejected (a validation error — a contact belongs to one
    partner, moving it silently is a footgun);
  - contact id matches no contact → rejected.
- **Clear (unset)**: a null `contactId` removes the primary marker and raises the change event. It does **not**
  unlink the contact — the contact stays a contact of the partner, just no longer the primary (unlinking is a
  separate concern on the contact). No contact is loaded and no ownership rule runs on a clear.
- `Partner.SetPrimaryContact` raises a **new** `PartnerPrimaryContactChangedDomainEvent` for both set and clear
  (setting the value it already holds — including null → null — is a no-op that raises nothing); a same-module
  handler appends a `PrimaryContactChanged` activity-log row (its description notes the set target or "cleared").
- The auto-adopt link mutates the Contact aggregate (`LinkToPartner`) in the same command, committed atomically
  with the partner change by the transaction behavior. The Contact has no activity log (directory two-axis), so
  only the Partner logs.

## Capabilities

### New Capabilities
- `partner-primary-contact`: choosing a partner's primary contact through its own endpoint, with the ownership /
  auto-adopt rule and the domain event.

### Modified Capabilities
- `partner-activity-log`: adds the `PrimaryContactChanged` action.

## Impact

- **Domain**: `Partner.SetPrimaryContact` raises `PartnerPrimaryContactChangedDomainEvent` (no-op when unchanged);
  new event class + a same-module handler (the [[domain-event-needs-handler]] unit).
- **Application**: `SetPartnerPrimaryContactCommand(Guid PartnerId, Guid? ContactId)` + handler: load partner
  (NotFound); when `ContactId` is set → load contact (Invalid if missing) and enforce ownership
  (null → `LinkToPartner` + save contact; this partner → ok; other → Invalid); when `ContactId` is null → clear
  (no contact load); `SetPrimaryContact`; save partner; return DTO. Activity handler writes `PrimaryContactChanged`.
- **Api / Contracts**: `PartnerApiRoutes.PrimaryContact = {Base}/{{id}}/primary-contact`;
  `SetPartnerPrimaryContactRequest { Guid? ContactId }`; `SetPartnerPrimaryContactEndpoint` (`PUT`, `srm:partners.manage`).
- **Infrastructure**: none — `PrimaryContactId` already persists.
- **Tests**: domain (event raised on set and on clear / no-op when unchanged); application (adopt when unlinked, ok
  when already this partner, reject foreign, reject missing contact, clear when null; activity row written).

> No migration (`PrimaryContactId` already a nullable column). Set and clear both ship now — the domain setter is
> already nullable, so leaving clear out would repeat the very half-built gap this change closes. Auto-clearing the
> primary when the contact is deactivated or unlinked elsewhere (cascade integrity) is a separate future change.
