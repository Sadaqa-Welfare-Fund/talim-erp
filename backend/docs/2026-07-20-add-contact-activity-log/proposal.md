## Why

Contact is the only SRM aggregate without an activity log — Partner, Campaign and Project all carry an append-only
timeline of the domain events they raise, Contact does not. That was deliberate: Contact was classified a
**directory two-axis** entity (a lookup record with a bare `IsActive`, nothing branching on its history), so its
`CreatedBy`/`LastModifiedBy` audit columns were judged enough.

The business now needs the **timeline**, not just "who last touched it": who deactivated a contact and when, when a
contact was linked to (or unlinked from) a partner, when it was adopted as a partner's primary. The audit columns
answer "latest actor" but not the ordered sequence. This change gives Contact an activity log, matching the other
three aggregates, **without** turning it into a status machine — Contact keeps its `IsActive` two-axis shape; it
gains events and a log, not a `SmartEnum`.

## What Changes

- **NEW** `ContactActivityLog` aggregate (append-only: `ContactId`, `Action`, `Description`, `OccurredOnUtc`),
  mirroring `PartnerActivityLog` / `CampaignActivityLog` / `ProjectActivityLog`, with its bespoke repository and a
  table + migration.
- The **audit-worthy acts raise domain events** (each idempotent — a no-op flip raises nothing):
  - `Create` → `ContactCreatedDomainEvent` (already exists) → logged `Created`;
  - `Activate` → **new** `ContactActivatedDomainEvent` → `Activated`;
  - `Deactivate` → **new** `ContactDeactivatedDomainEvent` → `Deactivated`;
  - `LinkToPartner` → **new** `ContactPartnerLinkChangedDomainEvent` (carries the new partner id, null on unlink) →
    `LinkedToPartner` (with the partner id) or `UnlinkedFromPartner`.
- Each event gets a same-module handler that appends one `ContactActivityLog` row (the existing
  `ContactCreatedDomainEventHandler` is changed from a debug log to a log-writing handler).
- **NEW** `GET /api/contacts/{id}/activity` — paged, newest-first, gated by `srm:contacts.read`.
- **Profile edits are not logged** (rename, channels, languages, additional emails/phones, job title, location) —
  consistent with the other aggregates, which log state/lifecycle acts, not every field edit; those stay covered by
  `LastModifiedBy`/`LastModifiedOnUtc`.

## Capabilities

### New Capabilities
- `contact-activity-log`: the append-only Contact timeline, the events its audit-worthy acts raise, and the read
  endpoint.

## Impact

- **Domain**: `ContactActivityLog` aggregate. `Activate`/`Deactivate`/`LinkToPartner` become idempotent and raise
  their events; add `ContactActivatedDomainEvent`, `ContactDeactivatedDomainEvent`,
  `ContactPartnerLinkChangedDomainEvent`. The domain reads no clock (`nowUtc` supplied by the caller — the setters
  gain a `nowUtc` parameter, as the Partner/Project transitions have).
- **Application**: handlers for the four events writing `ContactActivityLog` rows; `GetContactActivityQuery` +
  handler; `IContactActivityLogRepository`.
- **Infrastructure**: `ContactActivityLogRepository`, its EF configuration, and the migration.
- **Api / Contracts**: `ContactApiRoutes.Activity`; `ContactActivityLogResponse`; `GetContactActivityEndpoint`.
- **Callers**: `Activate`/`Deactivate`/`LinkToPartner` now take `nowUtc` — the contact update/set-active handlers
  and the partner primary-contact handler (which calls `LinkToPartner` on adopt) pass it.
- **Memory**: update `status-model-by-aggregate-richness` — Contact is now **directory two-axis + activity log**
  (a hybrid): it keeps `IsActive` (no status enum) but gains events and a log because the business needs the
  timeline. The pure "directory ⇒ no log" rule is amended for this case.
- **Tests**: domain (acts raise events, idempotent no-ops); application (handlers write the right rows; adopt-path
  link is logged; read query newest-first).

> A contact adopted as a partner's primary shows on both timelines: `LinkedToPartner` on the contact's log and
> `PrimaryContactChanged` on the partner's. No status enum is added — Contact stays two-axis.
