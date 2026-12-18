## 1. Domain

- [x] 1.1 In `Contact.cs`: replace `ContactStatus Status` with `bool IsActive` (default true); update the private constructor and backing state.
- [x] 1.2 In `Contact.Create`: drop the `ContactStatus? initialStatus` parameter; a contact is always born `IsActive = true`.
- [x] 1.3 Replace the guarded `Activate`/`Deactivate`/`Suspend` transitions with idempotent `Activate()` (sets `IsActive = true`) and `Deactivate()` (sets `IsActive = false`); no event, no `nowUtc`. Update the XML-doc block describing the lifecycle.
- [x] 1.4 Delete `Domain/Contacts/Enums/ContactStatus.cs`.
- [x] 1.5 Update `ContactsListSpecification` to filter by `bool? isActive` (`c.IsActive == isActive` when supplied) instead of `ContactStatus? status`.

## 2. Application

- [x] 2.1 Delete `Application/Features/Contacts/Commands/ChangeContactStatus/` (command, handler, validator).
- [x] 2.2 Add `Application/Features/Contacts/Commands/SetContactActive/` — `SetContactActiveCommand(Guid Id, bool IsActive)` (implements `ITransactional`), handler (load with references, route `IsActive` → `Activate()`/`Deactivate()`, update, map DTO), and validator (guard the id).
- [x] 2.3 `CreateContactCommand` + validator: remove the initial-status field and any status validation.
- [x] 2.4 `ContactDto`: replace `Status` (string) with `IsActive` (bool).
- [x] 2.5 `ContactMappers`: map `contact.IsActive` → `dto.IsActive`; remove status projection.
- [x] 2.6 `ListContactsQuery` + handler: replace the `status` filter field with `bool? IsActive`, threaded into the specification.

## 3. Infrastructure

- [x] 3.1 `ContactConfiguration`: drop the `Status` `HasConversion` mapping and its `HasIndex(c => c.Status)`; add `Property(c => c.IsActive)` (bool, required) and `HasIndex(c => c.IsActive)`.
- [x] 3.2 EF migration: the pre-existing SRM migration chain had 4 duplicate `InitialCreate` classes (broke the build) and dead Partner files; with the user's OK (dev, disposable DB) the chain was squashed and a fresh `InitialCreate` regenerated from the current model — the `Contacts` table is born with an `IsActive` boolean column + `IX_Contacts_IsActive` index, no `Status` column. No incremental conversion migration (there was no consistent baseline to convert from; the design's `Active → true` data conversion is moot on a fresh dev DB).

## 4. Api & Contracts

- [x] 4.1 Delete `Api/Endpoints/Contacts/ChangeContactStatusEndpoint.cs`; add `SetContactActiveEndpoint` (`POST .../active`, `SetContactActiveRequest` body, returns the whole contact, `srm:contacts.manage` policy).
- [x] 4.2 Delete `Shared/Talim.Erp.ApiContracts/Srm/Requests/ChangeContactStatusRequest.cs`; add `SetContactActiveRequest { bool IsActive }`.
- [x] 4.3 `GetCataloguesEndpoint`: remove the `["contactStatus"]` lookup entry; ensure `contactStatus` is rejected as an unknown `types` value.
- [x] 4.4 Update `CreateContactEndpoint` / `UpdateContactEndpoint` request shapes if they carry a status field (remove it).

## 5. Tests

- [x] 5.1 Delete `ContactStatusTransitionTests`.
- [x] 5.2 `ContactTests`: replace status assertions with `IsActive` (born active, `Activate`/`Deactivate` idempotent, no event raised).
- [x] 5.3 `ContactTestData` (unit + integration): drop status setup; build active contacts, add helpers for inactive.
- [x] 5.4 `ContactsListSpecificationTests` (unit + integration): rewrite status-filter cases as `isActive` cases.
- [x] 5.5 `ContactPersistenceTests` / `ContactHandlerPersistenceTests` / `ContactUpdatePersistenceTests`: assert `IsActive` round-trips as a boolean column; add a migration-conversion assertion (`Active → true`, `Inactive`/`Suspended` → `false`).
- [x] 5.6 `CreateContactCommandValidatorTests`: remove initial-status cases.
- [x] 5.7 Add a `SetContactActive` handler/endpoint test (activate, deactivate, idempotent no-op, response carries the whole contact).

## 6. Verify

- [x] 6.1 `dotnet build Talim.Erp.slnx` — 0 warnings, 0 errors.
- [~] 6.2 `dotnet test` — all non-integration projects green (SRM Domain 172, SRM Application 149, Architecture fitness 15, plus Identity/Notifications/SharedKernel/ApiGateway). Integration tests (Testcontainers) NOT run — Docker unavailable in this environment; the user must run them to exercise the squashed migration via `MigrateAsync`.
- [x] 6.3 Grep the backend for lingering `ContactStatus` references — none remain (only Partner/Campaign `Status` indexes in the new migration, which are the merge-model aggregates, untouched).
