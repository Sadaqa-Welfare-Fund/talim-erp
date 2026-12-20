## Slices

The change shipped as three stacked pull requests, each merging into the one below it.

### Slice 1 — domain and migration (PR #37, `feat/partner-risk-derived-domain`)

- [x] `RiskLevel.Unassessed`, value `0`, display name `Not assessed`
- [x] `RiskLevel.ForScore(decimal?)` — the single expression of the band table
- [x] `Partner` is born `Unassessed`; `SetAssessmentScore` derives the level
- [x] `PartnerRiskLevelChangedDomainEvent` and its handler, raised only on a band change
- [x] `20260822062456_DerivePartnerRiskLevelFromScore` — backfill only, empty `Down`
- [x] `PartnerRiskLevelBackfillTests` — the statement agrees with `ForScore` in every band

A Mediator `INotificationHandler` is required for every domain event: the source generator fails the build
(MSG0005) without one, so the event and its handler are one unit and cannot be split across slices.

### Slice 2 — remove the write paths (PR #38, `feat/partner-risk-derived-remove-writes`)

- [x] Delete `Partner.SetRiskLevel`
- [x] Drop `riskLevel` from `CreatePartnerRequest`/`Command` and `UpdatePartnerComplianceRequest`/`Command`
- [x] Drop the catalogue-membership rule from `CreatePartnerCommandValidator`
- [x] Delete `PartnerMappers.ToRiskLevel` and `Resolve<TEnum>`, and `CatalogueRule<TEnum>` with
      `IsOptionalCatalogue<TEnum>` — each had exactly one caller, all removed here
- [x] `ComplianceUpdate_LeavesTheDerivedRiskUntouched`

`ResolveList<TEnum>` and `CatalogueListRule<TEnum>` are also unreachable, but were already so before this
change. They are left alone rather than folded into an unrelated cleanup.

### Slice 3 — frontend (PR #40, `feat/partner-risk-derived-frontend`)

- [x] Remove the risk-level `Select` and its required rule from `PartnerForm.vue` and
      `PartnerComplianceModal.vue`
- [x] Drop `riskLevel` from `FormState`, the create/compliance partition, the form seed and both payload types
- [x] Keep it on the read types — still displayed everywhere, written nowhere
- [x] `riskTone` gains `Unassessed: 'neutral'`
- [x] The detail header drops the `" risk"` suffix for the unassessed state; the score block reads
      `No ratings yet`, so the two facts are not printed in identical words

**Slices 1 and 2 cannot merge independently.** Slice 1 alone leaves a contradictory system: the aggregate is
born `Unassessed` while `CreatePartnerCommandHandler` stamps `Low` over it, and a compliance update omitting
`riskLevel` overwrites a derived level. The derivation is only coherent once slice 2 removes the write paths.

Slices 2 and 3 should land together: between them the forms still send a field the server discards, so a user
picks a value that is thrown away and then watches a different one come back.
