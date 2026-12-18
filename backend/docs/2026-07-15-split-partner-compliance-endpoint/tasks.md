## 1. Partner aggregate (design D2, D3, D4)

- [x] 1.1 Split `SetClassification(Guid, RiskLevel?)` into `SetPartnerType(Guid partnerTypeId)` (keeps
  `Guard.Against.Default`) and `SetRiskLevel(RiskLevel riskLevel)` (design D2). Delete `SetClassification` —
  leaving it is leaving the fact/judgement bundle the split exists to remove
- [x] 1.2 `RiskLevel` loses its `?`: `public RiskLevel RiskLevel { get; private set; } = RiskLevel.Low;`, and the
  private constructor sets `RiskLevel = RiskLevel.Low` alongside the existing `DueDiligenceStatus.NotStarted` /
  `MouSigned = false` defaults (design D3)
- [x] 1.3 `SetDueDiligenceStatus`: `if (DueDiligenceStatus == status) return;` **before** the assignment and the
  `RegisterDomainEvent` (design D4). `SmartEnum` `==` is reference equality on the static instances
- [x] 1.4 Leave `SetAssessment`, `SetProgramAreaJudgements`, `SetServedProgramAreas`, `SignMou`,
  `ApproveForNewProjects`, `RevokeApprovalForNewProjects` and the status state machine **untouched** — they
  change caller, not shape

## 2. Infrastructure (design D3)

- [x] 2.1 **Check first**: has any shared environment applied `20260715021209_InitialCreate`? It is the only
  migration and is one day old. If no → regenerate it with `RiskLevel` `NOT NULL`. If yes → add an
  `AlterColumn` migration with `UPDATE "Partners" SET "RiskLevel" = 'Low' WHERE "RiskLevel" IS NULL` **before**
  the nullability change, or the alter fails on existing rows
- [x] 2.2 `PartnerConfiguration`: `builder.Property(p => p.RiskLevel).IsRequired()`, and the conversion loses its
  null-forgiving operator (`s => s!.Name` → `s => s.Name`) — the `!` was carrying the nullability this change removes
- [x] 2.3 Confirm the column is `character varying(20)` **not null** in the snapshot

## 3. Contracts (**BREAKING**)

- [x] 3.1 `PartnerApiRoutes`: remove `DueDiligence`, add `Compliance = $"{Base}/{{id}}/compliance"`. Leave
  `Approval` and `Mou` (design D1)
- [x] 3.2 `UpdatePartnerRequest`: remove `RiskLevel`, `RecommendationSummary`, `RedFlagIds`,
  `ProgramAreaJudgements`. Keep the profile fields
- [x] 3.3 New `UpdatePartnerComplianceRequest(string? RiskLevel, string? RecommendationSummary,
  IReadOnlyList<Guid>? RedFlagIds, IReadOnlyList<PartnerProgramAreaRequest>? ProgramAreaJudgements,
  string? DueDiligenceStatus)` — all optional, all full-replace
- [x] 3.4 Delete `SetPartnerDueDiligenceRequest`
- [x] 3.5 `PartnerProgramAreaRequest` currently lives in `CreatePartnerRequest.cs` and is now shared by the
  create and the compliance request — move it to its own file rather than have compliance reach into the
  create's file
- [x] 3.6 `CreatePartnerRequest` keeps its shape; only `riskLevel`'s meaning changes (null → `Low`)
- [x] 3.7 `PartnerResponse` / `PartnerDto`: `RiskLevel` stops being optional

## 4. Application

- [x] 4.1 `SetPartnerDueDiligence/` → `UpdatePartnerCompliance/`: command, validator, handler. The command carries
  the five assessment fields + `Id`
- [x] 4.2 `UpdatePartnerComplianceCommandHandler`: load → validate → `SetRiskLevel`, `SetAssessment`,
  `SetProgramAreaJudgements`, `SetDueDiligenceStatus` → save. `NotFound` on unknown id, mirroring
  `UpdatePartnerCommandHandler`
- [x] 4.3 The existence check follows the fields (design D6): the compliance handler checks **program areas
  (judged) → red flags**, keeping first-failure-wins. It takes `programAreaRepository` + `redFlagRepository`
  only
- [x] 4.4 `UpdatePartnerCommandHandler`: drop `redFlagRepository` entirely; drop the `SetAssessment` /
  `SetProgramAreaJudgements` / `SetClassification` calls; `SetPartnerType(request.PartnerTypeId!.Value)`
  replaces the classification call. The served/judged **union** in the program-area lookup dissolves — the
  profile handler checks served ids alone (design D6)
- [x] 4.5 `UpdatePartnerCommandValidator`: drop the risk-level and judgement rules (they move to the compliance
  validator). `UpdatePartnerComplianceCommandValidator` picks them up — including the `Serves`-is-not-a-judgement
  400 that `split-program-area-roles` D3 established, and the empty-program-area-id rule
- [x] 4.6 `PartnerMappers.ToRiskLevel(string?)` returns `RiskLevel` (not `RiskLevel?`), resolving null to
  `RiskLevel.Low` (design D3). `RefOrNull(partner.RiskLevel)` → the non-null projection, at both call sites;
  same for `ItemOrNull(dto.RiskLevel)`
- [x] 4.7 `CreatePartnerCommandHandler`: `ToRiskLevel` now returns `Low` for an omitted risk level — confirm it
  flows to `SetRiskLevel` rather than being dropped
- [x] 4.8 `PartnersListSpecification` is **unchanged**: `if (riskLevel is not null) Query.Where(p => p.RiskLevel
  == riskLevel)` — the *filter* argument stays nullable (absent = don't filter); only the *column* became
  non-null. Confirm this still compiles and means the same thing

## 5. Api

- [x] 5.1 `SetPartnerDueDiligenceEndpoint` → `UpdatePartnerComplianceEndpoint`: `Put(PartnerApiRoutes.Compliance)`,
  `Policies(PermissionPolicy.For(SrmPermissions.Partners.Manage))` — same permission, no new one (proposal:
  out of scope)
- [x] 5.2 `UpdatePartnerEndpoint`: stop passing the four assessment fields
- [x] 5.3 `SetPartnerApprovalEndpoint`, `SignPartnerMouEndpoint`, `ChangePartnerStatusEndpoint`: **not touched**

## 6. Tests

- [x] 6.1 **This is the change**: a profile update leaves risk level, summary, red flags and judgements standing;
  a compliance update leaves name, contact, address, partner type, countries, languages, served areas and bank
  accounts standing (spec scenarios)
- [x] 6.2 **Integration**: profile-update then reload from Postgres → assessment rows survive; compliance-update
  then reload → profile rows survive. The unit test passes on the in-memory aggregate even if EF writes the
  whole graph wrong — same lesson as `split-program-area-roles` 4.3
- [x] 6.3 Domain: `SetDueDiligenceStatus` to the **same** value raises no event; to a **different** value raises
  one (design D4). This is the guard's only proof
- [x] 6.4 Domain: a partner created without a risk level is `Low`; a compliance update omitting the risk level
  sets `Low`, it does not clear (spec) — assert on a partner whose level was `High`, or the test passes vacuously
- [x] 6.5 Domain: `SetPartnerType` does not touch `RiskLevel`, and `SetRiskLevel` does not touch `PartnerTypeId`
  (design D2)
- [x] 6.6 Application: an unknown red-flag id on `/compliance` is a validation error; an unknown judged
  program-area id reports `ProgramAreaJudgements`; program areas are still checked before red flags
- [x] 6.7 Application: a `Serves` role in `ProgramAreaJudgements` on `/compliance` is a 400, not a 500 — the rule
  moved endpoint, so its test moves with it
- [x] 6.8 `PartnerGovernanceHandlerTests`, `PartnerGovernanceTests`, `PartnerGovernancePersistenceTests`: the
  due-diligence cases move to the compliance surface; the approval and MoU cases stay exactly as they are
- [x] 6.9 Update the construction sites: `PartnerTestData` (×3), `UpdatePartnerCommandHandlerTests`,
  `UpdatePartnerCommandValidatorTests`, `PartnerUpdateTests`, `PartnerUpdatePersistenceTests`,
  `PartnerCatalogueReferenceValidationTests`, `PartnerMappersTests`
- [x] 6.10 `PartnerMappersTests`: `ToRiskLevel(null)` → `Low`, not null

## 7. Docs

- [x] 7.1 `backend/docs/API.md`: `/due-diligence` is gone, `/compliance` is in, `PUT /partners/{id}` is narrower.
  The headline is which endpoint owns what — a reader must not have to infer it from the field list
- [x] 7.2 Document that `riskLevel` defaults to `Low` on both create and compliance, and that there is no
  "not assessed" state (design D3 — the trade should be findable by whoever asks later)

## 8. Verify

- [x] 8.1 `SetClassification` and `SetPartnerDueDiligenceRequest` appear nowhere in `Services/` or `tests/`;
  `PartnerApiRoutes.DueDiligence` has no references
- [x] 8.2 `RiskLevel?` appears nowhere on the aggregate, the DTO, the response or the mapper return —
  `PartnersListSpecification`'s filter argument is the one legitimate survivor (task 4.8)
- [x] 8.3 Build the full solution (0 warnings / 0 errors)
- [x] 8.4 Run the full test suite — all green
- [x] 8.5 `dotnet ef migrations add` probe comes back **empty** — the model and the schema agree
- [x] 8.6 Confirm `PUT /{id}/approval`, `POST /{id}/mou` and `PUT /{id}/status` still work end-to-end. They were
  not supposed to change; verify that rather than assume it
