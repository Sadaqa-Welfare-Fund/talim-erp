## Why

`rebuild-srm-contacts-domain` fixed the Contact aggregate and made the build green, but Contacts is still
unreachable: there is no table, no repository, no handler and no endpoint. A contact cannot be created, read,
listed or edited by anyone.

It also left three requirements pinned but unproven. `contact-catalogue-references` demands that the language
navigation be mapped so a predicate can translate, that the id projection be ignored, and that a full-replace
write load its references first. All three are Infrastructure concerns, all three fail **silently** — as wrong
data, never as an error — and none could be verified without an EF configuration and a handler to drive it.
That is exactly the trio that was violated invisibly for the whole life of the Partner feature
(`partner-aggregate-loading`), and the reason nothing caught it was the absence of a handler test against a
real database.

This change closes both gaps at once, and they are the same gap: the way to make Contacts reachable is also
the only way to prove the mapping correct.

## What Changes

- **Persist the aggregate.** `ContactConfiguration` and `ContactLanguageConfiguration`, a `Contacts` DbSet, and
  a migration. The `Contacts` table, the `ContactLanguages` join table with its foreign keys, jsonb columns for
  the additional emails and phones, and the SmartEnums persisted by name.
- **Map the language collection through its navigation**, not its backing field, and ignore the id projection —
  the two mechanical requirements the list filters depend on, made concrete.
- **Add the bespoke repository.** `IContactRepository` / `ContactRepository` with `GetWithReferencesAsync`,
  deliberately not overriding `GetByIdAsync`, so a handler that needs the references cannot forget them
  silently.
- **Add `ExistsAsync` to `IPartnerRepository`.** A contact's create and update validate that the partner it
  links to exists; "does this partner id exist?" is a Partners rule and belongs on the Partners repository, not
  on a Contacts slice.
- **Five features and five endpoints**: `POST /api/contacts`, `GET /api/contacts/{id}`, `GET /api/contacts`
  (search, status, contact type, countries, languages, partner, paged), `PUT /api/contacts/{id}` (full replace)
  and `PUT /api/contacts/{id}/status` (Activate | Deactivate | Suspend).
- **Two permission keys**: `srm:contacts.read` and `srm:contacts.manage`, declared in `SrmPermissionManifest` —
  without which the reconciler will not seed them and the `PermissionKeyConsistencyTests` arch test fails.
- **Surface the three contact SmartEnums through the catalogue directory** — `contactType`, `contactStatus`,
  `contactChannel`. Three dictionary entries; no table, no query. Until this lands, the enums exist and no
  client can see them.
- **Prove the mapping against a real database.** The SRM integration tests run on real Postgres via
  Testcontainers, so the filter SQL translation, the full-replace round-trip and the handler-against-real-DB
  path are all provable here — the tests the previous change could not write.

## Capabilities

### New Capabilities

- `contact-persistence`: How a Contact is stored — the tables and columns, the foreign keys behind its country
  and partner references, the join table behind its languages, how the value objects and SmartEnums round-trip,
  and the two mapping requirements the filters depend on (map through the navigation; ignore the id
  projection).
- `contact-api`: The contact endpoints and their contracts — creating, reading, listing, full-replace editing
  and the lifecycle transition; the permissions each requires; which fields a create accepts versus an update;
  and the rule that every response carrying a full contact carries its references as stored.

### Modified Capabilities

- `catalogue-directory`: The aggregated directory's requirement enumerates the SmartEnum-sourced catalogues by
  name (risk level, partner status, program-area role, due-diligence status). Contact type, contact status and
  contact channel join that list, so the requirement's text changes.

## Impact

**Code — new (Infrastructure)**
- `Infrastructure/Persistence/Configurations/ContactConfiguration.cs` (+ `ContactLanguageConfiguration`)
- `Infrastructure/Persistence/Migrations/<timestamp>_AddContacts.cs`
- `Infrastructure/Repositories/ContactRepository.cs`

**Code — new (Application)**
- `Application/Contracts/Persistence/IContactRepository.cs`
- `Application/DTOs/ContactDto.cs`, `ContactListItemDto.cs`
- `Application/Features/Contacts/Mappers/` — `ContactMappers`, `IContactCatalogueNameResolver`,
  `ContactCatalogueNames`
- `Application/Features/Contacts/Commands/{CreateContact,UpdateContact,ChangeContactStatus}/`
- `Application/Features/Contacts/Queries/{GetContact,ListContacts}/`

**Code — new (Api / Contracts)**
- `Api/Endpoints/Contacts/` — five endpoints
- `Shared/Talim.Erp.ApiContracts/Srm/Constants/ContactApiRoutes.cs`
- `Shared/Talim.Erp.ApiContracts/Srm/Requests/` — create, update, change-status
- `Shared/Talim.Erp.ApiContracts/Srm/Responses/ContactResponse.cs`

**Code — modified**
- `Infrastructure/Persistence/SrmDbContext.cs` — `DbSet<Contact>`
- `Infrastructure/Extensions/SrmModuleExtensions.cs` — repository + name resolver registrations
- `Infrastructure/Authorization/SrmPermissions.cs` + `SrmPermissionManifest.cs` — the two keys
- `Api/Endpoints/Catalogues/GetCataloguesEndpoint.cs` — three entries, and its summary text
- `Application/Contracts/Persistence/IPartnerRepository.cs` + `Infrastructure/Repositories/PartnerRepository.cs`
  — `ExistsAsync`

**Tests — new**
- `Talim.Erp.Srm.Infrastructure.IntegrationTests` — `ContactPersistenceTests`,
  `ContactsListSpecificationTests`, `ContactUpdatePersistenceTests`, `ContactHandlerPersistenceTests`
- `Talim.Erp.Srm.Application.UnitTests` — the validators

**Database**
- **BREAKING for deployment ordering only**: a migration adds two tables and a foreign key from `Contacts` to
  `Partners`. No existing table is altered, no data is migrated — Contacts has never had a table, so there are
  no rows to move.

**Not affected**
- `Partner.PrimaryContactId` stays a bare `Guid` with no foreign key, as today. See the design: adding one
  would close a reference cycle between the two tables, and the standing decision is to keep the link as-is.
- The `Domain/Contacts` specifications and aggregate — written and tested in `rebuild-srm-contacts-domain`, used
  here unchanged.

**Out of scope**
- `DELETE /api/contacts/{id}` — not requested, and Contact is not `ISoftDelete`.
- The M2M partner↔contact the schema foresees; the link stays 1:N.
