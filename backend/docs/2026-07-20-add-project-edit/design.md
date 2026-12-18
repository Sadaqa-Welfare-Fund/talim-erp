## Context

`add-project-core` froze Project's edit surface: create + read + guarded transitions, no `PUT`. The reason is the
computed code (`YEAR-CAMPAIGNTYPE-COUNTRY-NN`) and the frozen money context — an arbitrary edit could desynchronise
the code or break the born-frozen exchange rate. This change adds the **safe subset** of the edit: the fields that
carry no invariant. It is deliberately small and additive; the fuller edit stays deferred.

## Goals / Non-Goals

**Goals:**
- A `PUT /api/projects/{id}` full-replace over title, priority, region, description, manager.
- Zero risk to the code, the status machine, the references, or the money context.

**Non-Goals:**
- Editing campaign/country/period/type (they feed the code) — deferred until the code-regeneration rule is
  decided.
- Editing currency/rate/goals (frozen at create) — deferred until phases/cost-breakdown define them.
- Any status change through the edit (that is the transition endpoints' job).

## Decisions

### D1 — One focused mutator, `SetDetails`, not per-field setters

`Project.SetDetails(title, priority, partnerId, region, description, managerUserId, targetQty, beneficiaryCount)`
replaces the whole editable slice in one call, guarding the required `title`/`priority`/`partnerId`. This keeps the
editable surface a single, auditable method — a reviewer sees exactly what a PUT can touch. No public setter for
code, status, the code-feeding references or the money context exists, so the aggregate makes the exclusion true by
construction, not by the handler remembering to skip fields.

### D0 — What "editable" actually means (correcting the first cut)

The first cut over-restricted by lumping `partnerId` with the code-feeding references. The code is
`{StartDate.Year}-{campaignTypeCode}-{countryCode}-{seq}` — **partner is not in it**, so editing the delivering
partner cannot desynchronise the code. The delivery goals (`targetQty`, `beneficiaryCount`) are typed targets, not
computed values, and "permanent at create" was a product default, not an invariant. So all three are safe to edit
now. What genuinely stays out is only what feeds the code (campaign, country, type, the *start year* of the
period) or the frozen money base (currency, rate).

### D2 — Full-replace PUT, matching the house

The house edit convention is full-replace (Partner, Contact, Campaign): the supplied values become the slice's
complete state, an omitted optional clears it. The request carries only the five editable fields; there is no
field for code/status/refs/money, so a client cannot even express them — the safest possible shape.

### D3 — Priority is the only closed-set field; validated stateless

Priority is a `ProjectPriority` SmartEnum; membership is checked in the validator (stateless), the aggregate the
backstop. Title is required and length-bounded; region/description length-bounded; manager is an unvalidated
`Guid?` (the same cross-module, no-`/me` treatment create gives it).

## Risks / Trade-offs

- **A client expecting to edit country/period gets no field** → intended; documented in the spec as the deferred
  boundary. The 400-less "no field to express it" is the safeguard.
- **The edit and the transitions both mutate the project** → orthogonal: the edit touches the detail slice, the
  transitions touch status. No overlap, no ordering hazard.

### D4 — Two deferred special-case editors, documented not built

Editing the code-feeding refs and the money context each needs a rule the detail edit must not fake, so each is a
separate future editor recorded in the spec:
- **Code-feeding editor** (campaign/country/type/start-year): must decide the computed code's fate on change —
  regenerate (and how the sequence/references react), version, or refuse. Not built here.
- **Money editor** (currency/rate): must decide how already-computed money (once cost-breakdown/phases exist)
  re-bases when the frozen rate changes. Not built here.

Until they exist, those fields change only through create (recreate the project). This is captured as a spec
requirement so the boundary is a decision, not a gap.

## Open Questions

None — the editable slice (title/priority/partner/goals/region/description/manager) vs the two deferred editors is
the whole design.
