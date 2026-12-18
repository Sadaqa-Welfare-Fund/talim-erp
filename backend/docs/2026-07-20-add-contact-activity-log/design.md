## Context

Contact was the one SRM aggregate without an activity log, by the aggregate-richness convention (directory
two-axis ⇒ no log). The business now needs an ordered timeline of a contact's state acts — deactivations, partner
links, adoptions-as-primary — which the `LastModifiedBy` audit columns cannot give (they hold only the latest
actor). This change adds the log by the same pattern the other three aggregates use, while keeping Contact's
two-axis shape (no status machine).

## Goals / Non-Goals

**Goals:**
- An append-only `ContactActivityLog` and a read endpoint, mirroring Partner/Campaign/Project.
- Log the audit-worthy acts: created, activated, deactivated, partner link changed.
- Keep Contact two-axis — no `SmartEnum` status.

**Non-Goals:**
- No logging of profile edits (rename/channels/languages/…): those are field updates, covered by
  `LastModifiedBy`, exactly as the other aggregates leave profile edits out of their logs.
- No status machine, no lifecycle states — `IsActive` stays a bare boolean.

## Decisions

### D1 — Log the state acts, not the profile edits

The logged actions are `Created`, `Activated`, `Deactivated`, `LinkedToPartner`, `UnlinkedFromPartner`. These are
the acts someone audits ("who took the contact offline?", "when did it move to this partner?"). Profile edits
change facts, not state, and stay out of the log — the same line Partner/Campaign/Project draw (they log
transitions and key acts, never every field write).

### D2 — Idempotent, event-raising setters carrying `nowUtc`

`Activate`, `Deactivate` and `LinkToPartner` become idempotent (a no-op flip raises nothing) and raise their event
after a real change. They gain a `nowUtc` parameter so the domain reads no clock — the same shape as the
Partner/Project transitions. `LinkToPartner(Guid? partnerId, DateTimeOffset nowUtc)` raises
`ContactPartnerLinkChangedDomainEvent(contactId, partnerId, nowUtc)` (partner id null on unlink); its handler
writes `LinkedToPartner`/`UnlinkedFromPartner`. The three new events plus the existing `ContactCreatedDomainEvent`
each have a same-module handler (the mandatory-handler rule).

### D3 — Contact becomes a directory-two-axis-with-log hybrid

The convention was "rich aggregate ⇒ log; directory two-axis ⇒ no log". Contact now sits between: it keeps
`IsActive` (no status enum, so not "rich"), but gains events and a log because the timeline is needed. This is a
deliberate amendment for Contact, recorded in memory — not a reclassification to a status machine.

### D4 — The adopt-as-primary path logs on both sides

When a partner adopts an unlinked contact as its primary (the `partner-primary-contact` flow), the handler calls
`contact.LinkToPartner(partner.Id, nowUtc)`, which now raises the link event → `LinkedToPartner` on the contact's
log. The partner's own `PrimaryContactChanged` row is unchanged. So the adoption is visible from both timelines,
each from its aggregate's viewpoint.

## Risks / Trade-offs

- **Setter signatures gain `nowUtc`** → the update/set-active handlers and the partner primary-contact handler
  pass it; a mechanical change, consistent with how the other aggregates' transitions already take `nowUtc`.
- **New aggregate + table + migration** → the standard activity-log cost, already paid three times; the fourth
  follows the same shape (bespoke repo, slice-local `MaxDescriptionLength`).
- **Amending the directory-no-log rule** → intended and documented; Contact is the exception the business drove,
  not a blanket change to the convention.

## Open Questions

None — logged action set, idempotent event-raising setters, the read endpoint, and the two-sided adopt logging are
all fixed. Profile-edit logging is explicitly out.
