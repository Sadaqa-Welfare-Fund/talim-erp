## 1. Domain

- [x] 1.1 `Partner.SetPrimaryContact(Guid? contactId, DateTimeOffset nowUtc)`: no-op when unchanged (including null → null); otherwise set `PrimaryContactId` (a contact id or null to clear) and raise `PartnerPrimaryContactChangedDomainEvent(Id, contactId, nowUtc)`. Domain reads no clock.
- [x] 1.2 Add `PartnerPrimaryContactChangedDomainEvent : DomainEventBase` (`PartnerId`, `Guid? ContactId`, `OccurredOnUtc`).

## 2. Application

- [x] 2.1 `SetPartnerPrimaryContactCommand(Guid PartnerId, Guid? ContactId)` (`ITransactional`). No required-contact validator (null is a legal clear).
- [x] 2.2 `SetPartnerPrimaryContactCommandHandler`: load partner (`NotFound`). If `ContactId` set → load contact via `IContactRepository` (`Invalid` "contact does not exist"); branch on `contact.PartnerId` — null → `contact.LinkToPartner(partner.Id)` + `contacts.UpdateAsync`; == partner → ok; other → `Invalid` "belongs to another partner". If `ContactId` null → clear (no contact load). `partner.SetPrimaryContact(ContactId, nowUtc)`; `partners.UpdateAsync`; resolve names; return `PartnerDto`.
- [x] 2.3 `PartnerPrimaryContactChangedDomainEventHandler`: append a `PartnerActivityLog` row with action `PrimaryContactChanged` (description names the contact or reads "cleared").

## 3. Api / Contracts

- [x] 3.1 `PartnerApiRoutes.PrimaryContact = $"{Base}/{{id}}/primary-contact"`.
- [x] 3.2 `SetPartnerPrimaryContactRequest { Guid? ContactId }` (null clears).
- [x] 3.3 `SetPartnerPrimaryContactEndpoint` — `PUT ProjectApiRoutes.PrimaryContact`, `Policies(srm:partners.manage)`, maps route id + body → command, returns `PartnerResponse`.

## 4. Tests

- [x] 4.1 Domain: `SetPrimaryContact` raises the event on set and on clear; no-op (same id, including null → null) raises nothing.
- [x] 4.2 Application: adopt when contact unlinked (link + primary, both persisted); ok when already this partner; reject foreign contact; reject missing contact; clear when null (primary removed, contact still linked); activity handler writes `PrimaryContactChanged`.

## 5. Verify

- [x] 5.1 `dotnet build Talim.Erp.slnx` — 0 warnings, 0 errors (build proves the new event has a handler).
- [x] 5.2 `dotnet test` — SRM domain + application unit + architecture green (integration where Docker is available).
