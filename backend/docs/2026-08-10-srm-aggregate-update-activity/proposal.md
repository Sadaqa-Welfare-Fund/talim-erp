## Why

SRM's five activity logs record transitions — `Activated`, `Suspended`, `Approved`, `DueDiligenceChanged` — and
nothing else. Editing a partner's profile, a contact's details, a campaign's period, a project's plan or a task's
data leaves **no trace at all**. Every `PUT` in the module is a full replace, and none of them raises an event, so
the largest category of user activity in the system is the one category the audit trail cannot see.

This is the gap that decides whether a system-wide Interaction History view is worth building. Without it the view
shows only status changes; with it, it shows what people actually do all day.

## What Changes

- A new application seam, `IAggregateChangeProbe`, answers "which properties of this tracked aggregate are dirty
  right now?" as a list of property names. Implemented in Infrastructure over the module `DbContext`'s change
  tracker.
- Six update commands gain a call, after their setters and before the repository write, that records the edit as a
  domain event carrying the detected field names:
  - `UpdatePartner` → `PartnerProfileUpdatedDomainEvent` → action `ProfileUpdated`
  - `UpdatePartnerCompliance` → `PartnerComplianceUpdatedDomainEvent` → action `ComplianceUpdated`
  - `UpdateContact` → `ContactUpdatedDomainEvent` → action `Updated`
  - `UpdateCampaign` → `CampaignUpdatedDomainEvent` → action `Updated`
  - `UpdateProject` → `ProjectUpdatedDomainEvent` → action `Updated`
  - `UpdateTask` → `TaskUpdatedDomainEvent` → action `Updated`
- Six `INotificationHandler`s append one row to the aggregate's existing activity log.
- **Field names only, never values.** The description reads `Partner profile updated (Name, Website).` A change
  that carries no values cannot leak one, so bank account numbers, IBANs, e-mail addresses and phone numbers are
  out of reach by construction rather than by a filter someone has to maintain.
- **A deny-list lives inside each aggregate**, naming the fields that already have an event of their own
  (`ManagerUserId`, `AssigneeUserId`, `PartnerId`, `DueDiligenceStatus`), so an edit that only touches those does
  not produce a second, redundant row beside the specific one.
- Two empty lists mean two different things, and the aggregate SHALL tell them apart:
  - detected nothing at all → the probe could not see it (owned value object, collection) → write the generic row
  - detected something, and the deny-list consumed all of it → already recorded → write nothing

Not in scope, by decision: the twelve catalogue update commands. Catalogue edits are not audit-relevant data for
this product right now.

No breaking changes. No migration — the five activity-log tables exist and their shape is unchanged.

## Capabilities

### New Capabilities

- `aggregate-change-probe`: the seam that reports which properties of a tracked aggregate are dirty, its
  contract, and the limits of what it can see (root-entry scalars only — owned value objects and collections are
  invisible to it).

### Modified Capabilities

None as MODIFIED. Each of the five activity-log specs gains an **ADDED** requirement covering the edit record; the
existing "every domain event appends one record" requirements describe the transition surface and are unchanged.

- `partner-activity-log`: adds the `ProfileUpdated` and `ComplianceUpdated` records
- `contact-activity-log`: adds the `Updated` record
- `campaign-activity-log`: adds the `Updated` record
- `project-activity-log`: adds the `Updated` record
- `task-activity-log`: adds the `Updated` record

## Impact

**SharedKernel / Application contracts**
- `IAggregateChangeProbe` — new seam, `Application/Common/` in SRM

**Infrastructure** (`Services/Talim.Erp.Srm/Infrastructure/`)
- `Persistence/AggregateChangeProbe.cs` — new, reads `SrmDbContext.ChangeTracker`
- `Extensions/SrmModuleExtensions.cs` — DI registration

**Domain** (`Services/Talim.Erp.Srm/Domain/`)
- Six new domain events under `<Aggregate>/Events/`
- Six new aggregate methods: `Partner.RecordProfileUpdated`, `Partner.RecordComplianceUpdated`,
  `Contact.RecordUpdated`, `Campaign.RecordUpdated`, `Project.RecordUpdated`, `TaskItem.RecordUpdated` — each
  holding its own deny-list

**Application** (`Services/Talim.Erp.Srm/Application/Features/`)
- Six command handlers gain the probe dependency and one call
- Five new `…UpdateActivityLogHandlers.cs` files (Partner holds two handlers)

**Tests**
- Domain unit tests: the event is raised, suppressed, or generic, per the two-empty-lists rule
- Application unit tests: one row per edit, with the expected action and description
- Integration tests: the probe's real behaviour against EF — what it detects and what it is blind to

**Unaffected**: no API surface, no permission key, no migration, no frontend change. The five activity tabs render
the new actions with derived labels and no work.
