## Context

The primary-contact capability is half-built: the aggregate has `SetPrimaryContact`, persistence has the column,
the DTO exposes it — but nothing sets it. Partner already treats discrete decisions (approval, MoU, compliance,
status) as their own endpoints rather than fields on the profile update, and primary-contact is the same shape: a
focused choice with its own rule. This change wires it as `PUT /{id}/primary-contact` and finishes the domain event.

## Goals / Non-Goals

**Goals:**
- One endpoint to set **or clear** the primary contact.
- Auto-adopt an unlinked contact (link + primary in one call); never steal a foreign one.
- Clear (contactId = null) removes the primary marker without unlinking the contact.
- Log the change on the partner activity log.

**Non-Goals:**
- No cascade auto-clear (clearing the primary automatically when the contact is deactivated or unlinked
  elsewhere) — a separate future change.
- No M2M contacts (the schema foresees it; today a contact links to one partner).
- No Contact activity log (Contact is a directory two-axis aggregate — no log by design).

## Decisions

### D1 — Its own endpoint (Partner "act" pattern)

`PUT /api/partners/{id}/primary-contact { contactId }`, `srm:partners.manage`, returns the whole partner. Not a
field on `PUT /{id}` (profile full-replace) — the same reasoning that keeps approval/MoU/compliance off the profile
update: a discrete decision with its own guard, not part of a profile replace. `PUT` (idempotent set of a single
reference), matching the compliance/status verbs.

### D2 — Set (auto-adopt / reject foreign) or clear

The command carries a nullable `ContactId`. When it is **set**, the handler loads the contact and branches on its
`PartnerId`:
```
contact.PartnerId is null            → contact.LinkToPartner(partner.Id)   (adopt) + set primary
contact.PartnerId == this partner    → set primary
contact.PartnerId == another partner → Result.Invalid("belongs to another partner")
contact not found                    → Result.Invalid("contact does not exist")
```
When it is **null**, the handler **clears** the primary — no contact is loaded, no ownership runs, and the contact
is **not** unlinked (clearing removes only the "primary" marker; the contact stays a contact of the partner).
Unlinking is a separate concern on the contact.

Adopt makes the common case (create contact, then point the partner at it) one call. Rejecting a foreign contact
protects the 1:N invariant — a contact belongs to exactly one partner, and silently reassigning it would strip it
from another partner without a trace. The adopt path mutates two aggregates (Partner + Contact) in one command;
the transaction behavior commits them atomically. Clear touches only the Partner.

### D3 — Domain event + activity log, no-op safe

`SetPrimaryContact(contactId, nowUtc)` sets the value (a contact id or null) and raises
`PartnerPrimaryContactChangedDomainEvent(partnerId, contactId, nowUtc)` for both set and clear; if the value is
unchanged (including null → null) it is a no-op that raises nothing (no spurious log row). A same-module handler
writes a `PrimaryContactChanged` activity-log row whose description names the target contact or reads "cleared" —
Partner is a rich aggregate whose events all log, so this event joins that set. Only the Partner logs; the
Contact's link change (on adopt) is silent (no Contact activity log).

## Risks / Trade-offs

- **Two aggregates in one command** → acceptable and already precedented (create-partner touches multiple); kept
  cohesive by the transaction behavior. The alternative (force a separate link call first) is worse UX for the
  common adopt case.
- **Foreign-contact rejection** → deliberate friction; reassigning a contact between partners, if ever needed, is
  its own explicit action, not a side effect of picking a primary.

## Open Questions

None — endpoint shape, the set (adopt/reject) and clear branches, and the event/log are fixed. Cascade auto-clear
is explicitly deferred.
