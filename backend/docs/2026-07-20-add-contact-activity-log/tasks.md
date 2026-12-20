## 1. Domain

- [x] 1.1 `ContactActivityLog` aggregate (`AuditableEntity, IAggregateRoot`): `ContactId`, `Action`, `Description`, `OccurredOnUtc`; slice-local `MaxDescriptionLength` const; `Create(contactId, action, description, occurredOnUtc)` factory (truncates description). Mirror `PartnerActivityLog`.
- [x] 1.2 Events: add `ContactActivatedDomainEvent`, `ContactDeactivatedDomainEvent`, `ContactPartnerLinkChangedDomainEvent (ContactId, Guid? PartnerId, OccurredOnUtc)`. `ContactCreatedDomainEvent` already exists.
- [x] 1.3 `Contact`: `Activate(DateTimeOffset nowUtc)` / `Deactivate(nowUtc)` idempotent — flip only on real change, raise the event. `LinkToPartner(Guid? partnerId, DateTimeOffset nowUtc)` idempotent — raise `ContactPartnerLinkChangedDomainEvent` on a real change.

## 2. Application

- [x] 2.1 `IContactActivityLogRepository` (bespoke, like `IPartnerActivityLogRepository`).
- [x] 2.2 Change `ContactCreatedDomainEventHandler` to append a `Created` `ContactActivityLog` row (was a debug log).
- [x] 2.3 Handlers for `ContactActivatedDomainEvent` → `Activated`, `ContactDeactivatedDomainEvent` → `Deactivated`, `ContactPartnerLinkChangedDomainEvent` → `LinkedToPartner` (partner id in description) / `UnlinkedFromPartner` (null).
- [x] 2.4 `GetContactActivityQuery(Guid ContactId, int PageNumber, int PageSize)` + handler (paged, newest-first, total count). Mirror `GetPartnerActivity`.
- [x] 2.5 Update the callers of the changed setters to pass `nowUtc` (from `TimeProvider`): the set-active handler, the update handler (if it toggles link), and the partner primary-contact handler (`contact.LinkToPartner(partner.Id, nowUtc)`).

## 3. Infrastructure

- [x] 3.1 `ContactActivityLogRepository` (EfRepository-based) + DI registration.
- [x] 3.2 `ContactActivityLogConfiguration` (table, `ContactId` index, `Action`/`Description` lengths).
- [x] 3.3 Regenerate the migration (dev DB recreated).

## 4. Api / Contracts

- [x] 4.1 `ContactApiRoutes.Activity = $"{Base}/{{id}}/activity"`.
- [x] 4.2 `ContactActivityLogResponse` (id, action, description, occurredOnUtc, createdBy) — mirror `PartnerActivityLogResponse`.
- [x] 4.3 `GetContactActivityEndpoint` — `GET .../activity`, `Policies(srm:contacts.read)`, paged.

## 5. Memory

- [x] 5.1 Update `status-model-by-aggregate-richness`: Contact is now **directory two-axis + activity log** — keeps `IsActive` (no status enum) but gains events and a log; the "directory ⇒ no log" rule is amended for Contact because the business needs the timeline.

## 6. Tests

- [x] 6.1 Domain: `Activate`/`Deactivate`/`LinkToPartner` raise their events on a real change and are no-ops (no event) when unchanged.
- [x] 6.2 Application: each handler writes the right action row (`LinkedToPartner` carries the partner id; `UnlinkedFromPartner` on null); the partner primary-contact adopt path logs `LinkedToPartner` on the contact; `GetContactActivity` returns newest-first with a total count.

## 7. Verify

- [x] 7.1 `dotnet build Talim.Erp.slnx` — 0 warnings, 0 errors (build proves the new events have handlers).
- [x] 7.2 `dotnet test` — SRM domain + application unit + architecture green (integration where Docker is available).
