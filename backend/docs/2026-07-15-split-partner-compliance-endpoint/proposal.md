## Why

`PUT /api/partners/{id}` writes two kinds of statement at once:

```
Name, Email, Phone, Address, Website   ┐
PartnerTypeId, CountryIds, LanguageIds ├→ what the partner IS.      Comes from the partner.
ServedProgramAreaIds, BankAccounts     ┘

RiskLevel, RecommendationSummary       ┐
RedFlagIds, ProgramAreaJudgements      ├→ what we MAKE OF the partner. Comes from compliance.
                                       ┘
```

`split-program-area-roles` already split the *storage* of these two — served areas and judgements survive each
other's writes. But the *endpoint* still bundles them: the person updating a phone number sends back the risk
level, and whoever assesses risk sends back the address. Each becomes the other's last-writer-wins.

The governance side has the mirror problem, from the other direction — three endpoints for what is one act:

```
PUT  /{id}/due-diligence  {status}            ┐
PUT  /{id}/approval       {approved, reason}  ├→ three round trips to record one review
POST /{id}/mou            ()                  ┘
```

But the three are not the same kind of thing, which is why this change unifies two and leaves the others alone:

| | kind | reversible | has an actor |
|---|---|---|---|
| risk, summary, red flags, judgements | assessment — an opinion, restated | yes, freely | no |
| due diligence | assessment — a process state | yes | no |
| **approval** | **act** — a decision with a justification | via revoke | yes |
| **mou** | **act** — somebody signed a paper on a date | **no** (`SignMou` is one-way) | yes |

The first two rows are *the current state of our opinion*, and a full-replace `PUT` states them honestly. The
last two are *things that happened*, with a `who` and a `when`; folding them into a full-replace body forces
`mouSigned: false` to mean something the domain has no operation for. So: the assessments merge, the acts stay.

## What Changes

- **`PUT /api/partners/{id}/compliance` is added**, owning the assessment surface in full-replace:
  `riskLevel`, `recommendationSummary`, `redFlagIds`, `programAreaJudgements`, `dueDiligenceStatus`.
  `dueDiligenceStatus` is **required** — every other field defaults when omitted, but its default would erase a
  process that happened rather than restate an opinion. The endpoint it replaces always required it.
- **`PUT /api/partners/{id}/due-diligence` is removed**, absorbed by `/compliance`. `dueDiligenceStatus` was
  never a lone field — it is the spine of the assessment the other four decorate.
- **`PUT /api/partners/{id}` sheds the four assessment fields.** It keeps the profile: identity, contact,
  address, partner type, countries, languages, served program areas, bank accounts.
- **`PUT /{id}/approval` and `POST /{id}/mou` are untouched.** Acts, not fields. Decided.
- **`Partner.SetClassification(partnerTypeId, riskLevel)` splits in two** — the same surgery
  `split-program-area-roles` did to `SetProgramAreas`, and for the same reason: it bundles a fact with a
  judgement, so the two endpoints would fight over one setter.
  - `SetPartnerType(Guid)` — profile.
  - `SetRiskLevel(RiskLevel)` — compliance.
- **`RiskLevel` becomes non-nullable, defaulting to `Low`.** Today `RiskLevel?` uses `null` for "not assessed";
  the decision is that a partner always carries a risk level and an unassessed one is `Low`. Requires a column
  change and a backfill. **This is a deliberate trade**: the "never assessed" state stops being representable,
  so a partner nobody has reviewed is indistinguishable from one reviewed and found low-risk. Accepted —
  revisit by adding `NotAssessed` to the enum if the distinction is ever needed.
- **`SetDueDiligenceStatus` gains a no-op guard.** Setting the status to what it already is raises no
  `PartnerDueDiligenceChangedDomainEvent`. Without it, every `/compliance` save re-announces a change that did
  not happen — harmless today (the handler only logs) and not harmless the day anything else subscribes.
- **The create keeps the assessment fields, all optional, with defaults.** `riskLevel` → `Low`; everything else
  → empty/null. Same precedent as `status`: settable at birth, not through the profile update.
- **BREAKING wire change**: four fields leave `UpdatePartnerRequest`; `PUT /{id}/due-diligence` stops existing.

## Capabilities

### Added Capabilities

- `partner-compliance`: the assessment surface as a capability of its own — what `/compliance` owns, why the
  acts (`approval`, `mou`) are excluded from it, that it is full-replace, that `riskLevel` always has a value
  defaulting to `Low`, and that restating the due-diligence status raises no event.

### Modified Capabilities

- `partner-catalogue-references`: "Updating a partner replaces its catalogue references in full" names
  `PUT /api/partners/{id}` as *the* full-replace contract, and its scenarios put red flags and judgements
  there. That is now false in a specific way: the sets still replace in full, but across **two** endpoints —
  countries/languages/served areas on the profile, red flags/judgements on compliance. The "Omitting the red
  flags clears them" scenario moves endpoint; the rule survives.

## Impact

- **Domain**: `Partner` — `SetClassification` splits into `SetPartnerType` + `SetRiskLevel`; `RiskLevel` loses
  its `?` and defaults to `Low` in the constructor; `SetDueDiligenceStatus` gains the no-op guard. No new
  collection, no new entity.
- **Infrastructure**: `PartnerConfiguration` (`RiskLevel` → `.IsRequired()`, and the conversion drops its `s!`)
  + the column becomes `NOT NULL`. The schema is one day old and has a single migration
  (`20260715021209_InitialCreate`), so this is either a regenerated `InitialCreate` or one small `AlterColumn`
  + backfill — decided in design, on whether any shared environment has applied it.
- **Contracts**: `UpdatePartnerRequest` (−4 fields), `UpdatePartnerComplianceRequest` (new),
  `SetPartnerDueDiligenceRequest` (deleted), `PartnerApiRoutes` (`DueDiligence` → `Compliance`),
  `CreatePartnerRequest` (unchanged shape; `riskLevel` semantics change), `PartnerResponse` /`PartnerDto`
  (`riskLevel` non-optional) — **breaking**.
- **Application**: `SetPartnerDueDiligence/` → `UpdatePartnerCompliance/` (command, validator, handler); the
  red-flag and judgement existence checks move out of `UpdatePartnerCommandHandler` into the new one, which
  drops `redFlagRepository` and keeps `programAreaRepository` on both sides (served on one, judged on the
  other); `PartnerMappers.ToRiskLevel` returns `Low` rather than `null`.
- **Api**: `SetPartnerDueDiligenceEndpoint` → `UpdatePartnerComplianceEndpoint`; `UpdatePartnerEndpoint`
  narrows. Both keep `PermissionPolicy.For(SrmPermissions.Partners.Manage)`.
- **Unchanged**: `SetPartnerApprovalEndpoint`, `SignPartnerMouEndpoint`, `ChangePartnerStatusEndpoint` and
  their commands; `Partner.SignMou`, `ApproveForNewProjects`, `RevokeApprovalForNewProjects`, the status
  state machine; `SetAssessment` and `SetProgramAreaJudgements` (they move caller, not shape); every
  `PartnerProgramAreas`/`PartnerRedFlags` table.
- **Tests**: `PartnerGovernanceHandlerTests`, `PartnerGovernanceTests`, `PartnerGovernancePersistenceTests`,
  `UpdatePartnerCommandHandlerTests`, `UpdatePartnerCommandValidatorTests`, `PartnerUpdateTests`,
  `PartnerUpdatePersistenceTests`, `PartnerCatalogueReferenceValidationTests`, `PartnerMappersTests`,
  `PartnerTestData` (×3). New coverage: the two endpoints not clobbering each other — the point of the change.

### Explicitly out of scope

- **A separate `srm:partners.compliance` permission.** Both endpoints keep `Partners.Manage`. Decided: the
  split is about coherent payloads, not about who may write them. If compliance ever becomes a distinct role,
  the endpoint boundary this change draws is exactly where that permission would attach — which is a reason to
  draw it now, not a reason to add the permission now.
- **Folding `approval` or `mou` into `/compliance`.** Decided, twice, on the reasoning in the table above.
- **`NotAssessed` on `RiskLevel`.** Considered and rejected in favour of defaulting to `Low`. The cost is
  recorded above so the trade is visible rather than rediscovered.
- **An audit trail on assessments** (who set this risk level, when, why). Still absent, still deliberate —
  `split-program-area-roles` deferred it for judgements and this change inherits that decision unchanged for
  the whole assessment surface. `/compliance` is where it would land.
- **A `PartnerComplianceUpdatedDomainEvent`** covering the whole save. Considered: it would make the five
  fields symmetric (today only due-diligence emits). Rejected — the due-diligence event carries real signal
  ("moved to Rejected"), and a save-shaped event would force subscribers to diff the payload to recover it.
- **Splitting the frontend forms.** The endpoint boundary permits it; nothing here requires it.
