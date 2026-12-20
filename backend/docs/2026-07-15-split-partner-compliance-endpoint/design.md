## Context

`split-program-area-roles` split the storage so two endpoints could write program areas without erasing each
other. It named the endpoint that would use it and stopped there. This is that endpoint.

The write surface today, sorted by who authors the statement rather than by which method holds it:

```
Partner.Rename                    ┐
Partner.SetContactDetails         │
Partner.SetCountries              ├─ profile     → PUT /partners/{id}
Partner.SetLanguages              │
Partner.SetServedProgramAreas     │
Partner.ReplaceBankAccounts       ┘

Partner.SetAssessment             ┐   summary + red flags — wholly judgement, moves intact
Partner.SetProgramAreaJudgements  ├─ assessment  → PUT /partners/{id}/compliance
Partner.SetDueDiligenceStatus     ┘   was its own endpoint

Partner.SetClassification         ←─ STRADDLES: partnerTypeId (profile) + riskLevel (assessment)

Partner.SignMou                   ┐
Partner.ApproveForNewProjects     ├─ acts        → unchanged, own endpoints
Partner.RevokeApprovalForNewProjects ┘
Partner.Activate/Suspend/Archive/Restore ─ lifecycle → unchanged
```

Every method sorts cleanly except one. `SetClassification` is the last setter straddling the fact/judgement
line — the crack `split-program-area-roles` explicitly deferred to this change.

## Goals / Non-Goals

**Goals:**
- One endpoint owns the assessment; the profile endpoint cannot touch it, and vice versa.
- Three governance endpoints become one, without pretending acts are fields.
- `riskLevel` always has a value.

**Non-Goals:**
- Folding `approval` or `mou` in (decided: they are acts — D1).
- A `srm:partners.compliance` permission (decided: `Partners.Manage` stays on both).
- An audit trail on assessments (still deferred, inherited from `split-program-area-roles`).
- Splitting the frontend forms.

## Decisions

### D1 — Assessments merge, acts stay out

The line is not "governance vs profile", it is **state vs event**.

An assessment answers *what do we currently think?* It is idempotent, restatable, and has no natural actor —
re-sending the same risk level changes nothing and means nothing happened. A full-replace `PUT` says exactly
that.

An act answers *what happened, and who did it?* `SignMou` records a person and a date, and there is no
`UnsignMou` — signing is one-way because in the world it models, it is. Put `mou` in a full-replace body and
you must answer what `mouSigned: false` does:

```
{ mouSigned: false }  →  invent UnsignMou()      → "signed" stops meaning signed
                      →  400                      → a field you may only ever send one value for
                      →  silently ignore          → the contract lies
```

All three are worse than a `POST /{id}/mou` that already works. Approval is the same shape one step softer: it
*is* reversible, but through `RevokeApprovalForNewProjects` — a deliberate act with its own justification. A
`reason` field floating in a 5-field assessment body is a reason for *what*?

Due diligence goes the other way and joins the merge: `NotStarted → InProgress → Approved` is a state someone
observes, not an act someone performs. It has no actor recorded today, which is the tell.

**But it is required on the request, and it is the only field that is.** This surfaced while writing the
contract, not while writing the spec. Full-replace means every omitted field takes a default — and due
diligence is the one field whose default *destroys* something. `riskLevel: null → Low` restates an opinion;
`dueDiligenceStatus: null → NotStarted` would erase a process that actually happened, roll `Approved` back to
`NotStarted`, and fire `PartnerDueDiligenceChanged` announcing a regression nobody performed. The endpoint it
replaces (`PUT /{id}/due-diligence`, `SetPartnerDueDiligenceRequest(string Status)`) always required it; making
it optional now would be a silent loosening, not a simplification.

The alternative — optional, and omitted means "keep the current value" — was rejected for making `null` mean
replace on four fields and patch on the fifth, in one payload. That is the hybrid contract this design already
turned down for `mou`.

- **Alternative (rejected):** everything in `/compliance`, with the acts as optional sub-objects applied only
  when present. One endpoint, but a contract that is full-replace in one half and patch in the other — and
  `mou.signed: false` still needs an answer. The unification is cosmetic; the seam just moves inside the
  handler.

### D2 — `SetClassification` splits, or the two endpoints fight over it

```csharp
public void SetClassification(Guid partnerTypeId, RiskLevel? riskLevel)
{
    PartnerTypeId = partnerTypeId;   // fact — the partner's own type
    RiskLevel = riskLevel;           // judgement — our assessment
}
```

Both endpoints need half of it. Whoever calls it writes both halves, so the caller that only knows one must
invent the other — the profile handler would have to read the current risk level and pass it back, and the
compliance handler the same for the partner type. That is read-modify-write dressed up as a setter, and it
loses the last write under concurrency.

```csharp
SetPartnerType(Guid partnerTypeId)   → PUT /partners/{id}
SetRiskLevel(RiskLevel riskLevel)    → PUT /partners/{id}/compliance
```

Same surgery as `SetProgramAreas` → `SetServedProgramAreas` + `SetProgramAreaJudgements`, same reason, and the
pattern is now established rather than invented.

### D3 — `RiskLevel` non-nullable, defaulting to `Low`

Decided. `RiskLevel` has no `NotAssessed` member, so `null` was carrying that meaning implicitly:

```
DueDiligenceStatus.NotStarted   ← the enum has a word for "not yet"
RiskLevel                        ← it does not; hence RiskLevel?
```

The decision is that a partner always carries a risk level, and an unreviewed one is `Low`. The field loses its
`?`, the column becomes `NOT NULL`, `ToRiskLevel(null)` returns `Low`, and `null` on `/compliance` means `Low`
too — not "clear it". Consistency between the create and the update is the whole point; a default that only
applied at birth would leave both states reachable with no way to tell which produced which.

**The trade, recorded because it is real and was argued:** "never assessed" stops being representable. A partner
nobody has looked at is indistinguishable from one reviewed and found low-risk — in a list, in a filter
(`riskLevel >= High` misses it), in a "% assessed" report (it says 100%). The information is destroyed at write
time, so it cannot be recovered later.

- **Alternative (rejected):** add `NotAssessed` to the enum. Keeps the distinction and makes the absence loud
  instead of hiding it behind a green "Low" badge. Rejected on cost — enum, migration, catalogue directory,
  every front-end that renders a risk badge. **Revisit if** anyone asks "how many partners have we actually
  assessed?" — the answer is not in the data any more.

### D4 — The no-op guard belongs in the aggregate

```csharp
public void SetDueDiligenceStatus(DueDiligenceStatus status, DateTimeOffset nowUtc)
{
    if (DueDiligenceStatus == status) return;   // nothing changed → nothing happened
    …
    RegisterDomainEvent(new PartnerDueDiligenceChangedDomainEvent(…));
}
```

`/compliance` is full-replace, so every save re-sends the due-diligence status whether or not it moved. Without
the guard, `PartnerDueDiligenceChangedDomainEvent` fires on saves that changed nothing — the event's name
becomes a lie.

Harmless today: the handler only calls `LogInformation`. That is the argument *for* doing it now — it costs one
line while nothing depends on it, and the day someone hangs a notification or an audit row off that event, the
bug ships silently as spam.

In the aggregate, not the handler: the invariant is "this event means the status moved", which is the
aggregate's to keep. A handler-side check would only cover the one caller that remembered.

`SmartEnum` equality is reference equality on the static instances, so `==` is correct here.

### D5 — Only due diligence keeps an event, and the asymmetry is the point

Four assessment fields raise nothing; the fifth raises an event. Considered replacing all five with one
`PartnerComplianceUpdatedDomainEvent` for symmetry — rejected.

The due-diligence event carries a specific fact ("moved to `Rejected`") that a subscriber can act on. A
save-shaped event carries "someone saved the compliance form", forcing every subscriber to diff the payload to
recover the fact the current event hands them. Symmetry is not worth converting signal into noise. Four fields
are silent because opinions changing is not news; a due-diligence outcome is.

### D6 — The existence check follows the fields

`UpdatePartnerCommandHandler` today validates five catalogues in a pinned order that the spec fixes: partner
type → countries → languages → program areas → red flags. The fields split across two handlers, so the check
does too:

```
UpdatePartnerCommandHandler        partnerType → countries(+address) → languages → servedProgramAreas
                                   (drops redFlagRepository entirely)

UpdatePartnerComplianceHandler     programAreas(judged) → redFlags
```

The union that D4 of `split-program-area-roles` built — served ids `.Concat(` judged ids `)` into one
program-area lookup — **dissolves**, because the two fields no longer arrive in the same request. Each handler
looks up its own. That was a per-request optimisation, not a rule; the pinned order survives within each
handler, and "report the first failing catalogue" survives per endpoint.

## Risks / Trade-offs

- **"Never assessed" is unrepresentable** (D3) → Accepted, escape hatch recorded: add `NotAssessed`.
- **The schema is greenfield, so the backfill is nearly free — verify that before relying on it.** There is one
  migration (`20260715021209_InitialCreate`, created 2026-07-15) and `RiskLevel` is `nullable: true` in it. No
  migration history exists to preserve, so this is a column-nullability change on a table whose only migration
  is its creation. Two routes, and the choice is not ours to guess:
  - **Regenerate `InitialCreate`** — no second migration, `RiskLevel` is simply `NOT NULL` from the start.
    Only legitimate if no shared environment has applied it.
  - **Add a migration** with `AlterColumn` + `UPDATE Partners SET "RiskLevel" = 'Low' WHERE "RiskLevel" IS NULL`
    — correct regardless, costs one extra migration file.

  Were rows to exist, the backfill would be a one-way door: after it runs no row remembers it was unassessed.
  At one-day-old greenfield that is theoretical, which is exactly why the task pins "check first" rather than
  assuming.
- **Two endpoints, one aggregate, last-writer-wins between them.** A profile save and a compliance save racing
  on the same partner: each loads, mutates its own slice, and saves the whole aggregate. The *fields* do not
  collide (D2 guaranteed that), but the EF write does — no optimistic concurrency token is in play. → Same
  exposure as today with one endpoint; the split does not add a token and does not need one at this scale.
  Noted so it is not rediscovered as a surprise.
- **Breaking wire change with no deprecation** → Accepted, consistent with `split-program-area-roles`: no
  production consumer.
- **`RiskLevel` default `Low` is invisible in the request.** A client omitting the field gets `Low` and gets no
  signal that it happened. → Inherent to the decision, not a defect of it.
