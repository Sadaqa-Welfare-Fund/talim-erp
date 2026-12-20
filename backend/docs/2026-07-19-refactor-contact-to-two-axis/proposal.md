## Why

Contact's lifecycle is modelled as a three-state `ContactStatus` SmartEnum (`Active | Inactive | Suspended`) with guarded transitions — a merge-model borrowed from the rich Partner aggregate. Contact is not a rich aggregate: it is a directory record (a person, their channels, their country), the SRM analog of sadaqa's `Supplier`. sadaqa models directory entities with a plain `bool IsActive` two-axis flag, not a status machine. The current model conflates visibility with progress (the D4 trap): `Inactive` is `IsActive = false` wearing a progress-state costume, and `Suspended` is a third state nothing branches on. Aligning Contact to the `Supplier` precedent removes the mismatch and the dead state.

## What Changes

- **BREAKING** Replace the `ContactStatus` SmartEnum (`Active | Inactive | Suspended`) with a `bool IsActive` on the Contact aggregate. A contact is born `IsActive = true`.
- **BREAKING** Drop the `Suspended` state entirely — it carries no branching rule. Existing `Suspended` contacts migrate to `IsActive = false`, alongside `Inactive`.
- Replace the guarded transitions `Activate` / `Deactivate` / `Suspend` with `Activate()` (sets `IsActive = true`) and `Deactivate()` (sets `IsActive = false`), matching `Supplier`. No domain event, no `nowUtc` — a directory flip is not an auditable ceremony.
- **BREAKING** Replace the `ChangeContactStatus` command/endpoint (`PUT .../status`, target status name) with `SetContactActive` (`POST .../active`, `{ bool IsActive }`), copying the `SetSupplierActive` shape.
- **BREAKING** Contact create no longer accepts an initial status; a contact is always born active.
- **BREAKING** `ContactDto` exposes `bool IsActive` (raw, `SupplierDto`-style) instead of a `Status` string. No display string is returned; the frontend maps the boolean to a label.
- **BREAKING** The contact list filter changes from `status` (enum name) to `isActive` (`bool?`).
- **BREAKING** Remove the `contactStatus` catalogue lookup from the catalogues endpoint — a boolean has no lookup list; the frontend uses a toggle.
- Migrate the `Status` text column to an `IsActive` boolean column (with its index).

## Capabilities

### New Capabilities
<!-- none -->

### Modified Capabilities
- `contact-aggregate`: the lifecycle requirement changes from a three-state guarded status machine to a two-state `IsActive` flag; `Suspended` is removed.
- `contact-api`: the status-change endpoint becomes a set-active endpoint; create drops the initial-status input; the DTO returns `IsActive` instead of `Status`.
- `contact-persistence`: the persisted `Status` text column becomes an `IsActive` boolean column and index.
- `contact-list-filters`: filtering by status becomes filtering by `isActive`.
- `catalogue-directory`: the `contactStatus` lookup key is removed from the catalogues directory.

## Impact

- **Domain**: `Contact.cs` (property, factory, transitions), delete `ContactStatus.cs`.
- **Application**: delete `Commands/ChangeContactStatus/*`, add `Commands/SetContactActive/*`; `CreateContact` command + validator (drop status); `ContactMappers`; `ContactDto`; `ListContacts` query + `ContactsListSpecification`.
- **Infrastructure**: `ContactConfiguration` (column + index), a new EF migration converting `Status` → `IsActive`.
- **Api**: delete `ChangeContactStatusEndpoint`, add `SetContactActiveEndpoint`; `GetCataloguesEndpoint` (remove `contactStatus`).
- **Contracts**: delete `ChangeContactStatusRequest`, add `SetContactActiveRequest`.
- **Tests**: delete `ContactStatusTransitionTests`; rewrite `ContactTests`, `ContactsListSpecificationTests` (unit + integration), `ContactPersistenceTests`, `ContactHandlerPersistenceTests`, `ContactUpdatePersistenceTests`, `CreateContactCommandValidatorTests`, `ContactTestData` (unit + integration).
- **Frontend**: no current contact-status references found; a future status UI consumes `isActive` as a toggle.
