## Context

Contact is the second SRM aggregate, modelled after the rich Partner: a three-state `ContactStatus` SmartEnum
(`Active | Inactive | Suspended`) with guarded transitions and a `PUT .../status` endpoint that names the target
state. But Contact is not rich — it is a directory record (a person, their channels, their one country). The
house's own reference, sadaqa, models directory entities differently: `Supplier` carries a plain `bool IsActive`
with `Activate()` / `Deactivate()` and a `POST .../active` endpoint, no status machine, no events. sadaqa's
convention is that model shape follows aggregate richness — a rich lifecycle aggregate (`Asset`) gets a merge
SmartEnum with events; a directory entity (`Supplier`) gets a two-axis `IsActive` flag. Contact belongs in the
second bucket, and today sits in the first.

This is the first of a sequence of small, single-concern changes aligning SRM state machines to the sadaqa
patterns. It touches Contact only. Partner and Campaign (which stay merge-model, gaining domain events + activity
log) are separate later changes.

## Goals / Non-Goals

**Goals:**
- Replace `ContactStatus` with `bool IsActive`, matching the `Supplier` precedent exactly (flag, `Activate`/
  `Deactivate`, `POST .../active`, raw `IsActive` in the DTO).
- Remove the dead `Suspended` state; fold `Inactive` and `Suspended` into `IsActive = false`.
- Migrate stored data losslessly (as far as the two-state model allows).

**Non-Goals:**
- Domain events or an activity log on the activeness flip — `Supplier` has neither; a directory flip is not
  auditable ceremony. (Partner/Campaign get events + log in their own later changes.)
- Any change to Partner or Campaign status.
- Any new frontend status UI — no current contact-status frontend references exist; a future UI consumes the
  boolean as a toggle.
- Preserving the `Suspended` distinction. It is deliberately collapsed; a contact that was suspended is
  indistinguishable from one that was deactivated after this change.

## Decisions

### D1 — `bool IsActive`, not a two-member SmartEnum

A two-member `SmartEnum` (`Active | Inactive`) would keep the enum machinery. Rejected: the whole point is to
match `Supplier`, which uses a bare boolean. `catalogues` D-rule ("does anything read it and decide?") says a set
nothing branches on is not a SmartEnum; nothing branches on activeness, so it is a boolean. This also removes the
`contactStatus` catalogue lookup — a boolean has no lookup list.

### D2 — Transitions kept as named methods, made idempotent, no events

`Activate()` / `Deactivate()` stay as named aggregate methods (not a public setter) so mutation still flows
through the aggregate. Unlike the old guarded transitions they are **idempotent** — activating an active contact
is a no-op, not a `BusinessRuleViolationException` — because a boolean has no illegal move. This matches
`Supplier.Activate`/`Deactivate`. No `nowUtc`, no `RegisterDomainEvent`: `Supplier` raises nothing, and adding an
event here would drag in the `domain-event-needs-handler` obligation for no gain.

### D3 — `SetContactActive`, a straight copy of `SetSupplierActive`

Delete `Commands/ChangeContactStatus/*` and the `ChangeContactStatusEndpoint` / `ChangeContactStatusRequest`.
Add `SetContactActive` (command `{ Id, bool IsActive }` + handler + endpoint `POST .../active` + request
`{ bool IsActive }`), routing `IsActive` to `Activate()`/`Deactivate()`. One difference from sadaqa: the SRM
endpoint returns the whole contact (the existing SRM convention — every write returns the full aggregate with
references), so the handler still loads via the references-loading repository method and maps the DTO, whereas
`SetSupplierActive` returns `NoContent`.

### D4 — DTO exposes raw `IsActive`, no display string

`ContactDto.Status` (string) becomes `ContactDto.IsActive` (bool), matching `SupplierDto`. No `"Active"`/
`"Inactive"` display string is returned; the frontend maps the boolean to a label. Keeps the contract minimal and
the mapper trivial.

### D5 — Create is always born active

`CreateContact` drops its `initialStatus` input entirely (command, validator, endpoint request). The factory
`Contact.Create` drops its `ContactStatus? initialStatus` parameter; a contact is always born `IsActive = true`,
as `Supplier` is. This removes the only path that could create a non-active contact and matches the "born active"
requirement.

### D6 — Column migration converts, never preserves the third state

`ContactConfiguration` drops the `Status` `HasConversion` mapping and index; adds `IsActive` (bool, non-nullable)
with an index. The EF migration replaces the column and converts in one step: `Status = 'Active' → true`,
everything else (`'Inactive'`, `'Suspended'`) `→ false`. `Suspended` information is intentionally lost — it has
no home in the two-state model and no rule depended on it.

## Risks / Trade-offs

- **`Suspended` semantics are lost on migration** → Accepted by decision. No rule branched on `Suspended`; it was
  dead. If a real "temporarily blocked" concept is ever needed, it returns as its own explicit field, not by
  reviving the enum.
- **Idempotent transitions drop a signal** → The old model rejected activating an already-active contact (a 400);
  the new one silently succeeds. This matches `Supplier` and is the correct semantics for a flag — a caller
  setting the state it wants should not have to know the current state. No consumer relied on the rejection.
- **Data migration is one-way** → Once `Suspended` rows collapse to `false`, a rollback of the code cannot
  recover which `false` rows were formerly suspended. Mitigation: the migration is trivial to reason about and
  the distinction is non-load-bearing; a rollback restores the column shape but not the lost third value, which
  is acceptable because nothing reads it.
- **Endpoint/route contract changes** (`PUT .../status` → `POST .../active`, `status` filter → `isActive`) →
  BREAKING for any API client. Mitigation: the frontend has no contact-status references today; the SRM API is
  pre-release. Documented as BREAKING in the proposal.

## Migration Plan

1. Land the domain, application, infrastructure, api and contract changes together (single aggregate, one module).
2. Generate the EF migration converting `Status` → `IsActive` with the `Active → true` / else `→ false` rule and
   moving the index.
3. Rewrite the affected tests (unit + integration) in the same change.
4. Deploy: `MigrateAsync` runs the conversion at startup (advisory-locked, per the existing `MigrationRunner`).
5. Rollback: revert the code; the column-shape rollback is available via `ef migrations remove` before deploy, but
   post-deploy the lost `Suspended` distinction is not recoverable (accepted above).

## Open Questions

None — all decisions locked with the user (two-axis `IsActive`, drop `Suspended`, raw `IsActive` DTO, follow the
`Supplier` pattern). The external "D4 doc" was explicitly set aside.
