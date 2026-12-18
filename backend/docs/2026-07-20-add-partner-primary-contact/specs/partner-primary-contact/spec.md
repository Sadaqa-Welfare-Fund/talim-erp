## ADDED Requirements

### Requirement: A partner's primary contact is chosen through its own endpoint

The system SHALL expose `PUT /api/partners/{id}/primary-contact` carrying `{ contactId? }`, gated by
`srm:partners.manage`, which sets or clears the partner's `PrimaryContactId` and returns the whole partner. This
does not travel as a field on the partner profile update — it is a discrete decision with its own ownership rule,
like the approval, MoU and compliance endpoints.

When a `contactId` is **supplied**, the endpoint SHALL enforce contact ownership before setting the primary:

- if the contact does not exist, the request SHALL be rejected with a validation error;
- if the contact's partner is **null**, the contact SHALL be **adopted** — linked to this partner and made primary
  in the same command (committed atomically);
- if the contact already belongs to **this** partner, it SHALL simply be made primary;
- if the contact belongs to **another** partner, the request SHALL be rejected with a validation error (a contact
  belongs to one partner; it is not silently reassigned).

When `contactId` is **null**, the endpoint SHALL **clear** the primary — removing the marker without unlinking the
contact (the contact stays a contact of the partner). No contact is loaded and no ownership rule runs on a clear.

Setting the primary contact to the value it already holds (including null → null) SHALL be a no-op.

#### Scenario: An unlinked contact is adopted and made primary

- **WHEN** the endpoint is called with a contact whose partner is null
- **THEN** the contact is linked to this partner and set as its primary, both committed together, and the response
  carries the new `primaryContactId`

#### Scenario: A contact already on this partner is made primary

- **WHEN** the endpoint is called with a contact already linked to this partner
- **THEN** the partner's primary contact becomes that contact, the link unchanged

#### Scenario: A contact of another partner is rejected

- **WHEN** the endpoint is called with a contact linked to a different partner
- **THEN** the request is rejected with a validation error and neither the partner nor the contact changes

#### Scenario: A missing contact is rejected

- **WHEN** the endpoint is called with a contact id that no contact matches
- **THEN** the request is rejected with a validation error

#### Scenario: A null contact id clears the primary

- **WHEN** the endpoint is called with a null contact id on a partner that has a primary
- **THEN** the partner's primary contact is cleared, the contact remains linked to the partner, and the change is
  logged

#### Scenario: Setting the same primary is a no-op

- **WHEN** the endpoint is called with the contact that is already the primary (or null when there is none)
- **THEN** the primary is unchanged and no activity-log row is appended

### Requirement: Choosing the primary contact raises a domain event

`Partner.SetPrimaryContact` SHALL raise a `PartnerPrimaryContactChangedDomainEvent` carrying the partner id, the
new contact id (**null when cleared**) and the timestamp, unless the value is unchanged (a no-op raises nothing).
The event SHALL have a same-module `INotificationHandler`, so it dispatches on commit and the build succeeds.

#### Scenario: Changing the primary raises its event

- **WHEN** a partner's primary contact changes to a new contact
- **THEN** the partner registers a `PartnerPrimaryContactChangedDomainEvent` with the partner id, the new contact
  id and the timestamp

#### Scenario: The event has a handler

- **WHEN** the module is built
- **THEN** the event has a same-module handler, so the build succeeds and the event dispatches on commit
