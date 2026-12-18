## Why

`Partner.Create` takes only the name; `CreatePartnerCommandHandler` then drives the aggregate to its real initial state through ~8 separate `Set*` calls. Between those calls the aggregate is partially initialized, so a cross-field invariant can't be enforced at construction — and today those attribute setters exist for the sole purpose of driving creation (only the create handler calls them; there is no update path). The reference repo constructs aggregates valid from the factory (`Asset.Create(...)` takes the full initial attribute set; setters are reserved for loose FKs and behaviours). This makes `Partner` valid the moment it exists.

## What Changes

- `Partner.Create` accepts the full initial attribute set via a domain parameter object `PartnerProfile` (scalars + already-resolved value objects/SmartEnums + collections + bank accounts). The factory applies them and runs the bank-account "one official account" invariant during construction, so a new `Partner` is valid on birth.
- Remove the create-only attribute setters (`SetContact`, `SetAddress`, `SetRiskLevel`, `SetRecommendation`, `SetProgramAreas`, `SetCountries`, `SetLanguages`, `SetRedFlags`, `SetPartnerType`) — they only served the create path and return with an `UpdatePartner` slice later (with update semantics).
- Keep the behavioural methods unchanged: `ApproveForNewProjects` / `RevokeApprovalForNewProjects`, `SignMou`, `SetDueDiligenceStatus`, `AddBankAccount`, `Rename`, and `SetPrimaryContact` (loose FK, analogous to sadaqa's `SetSupplier`).
- `CreatePartnerCommandHandler` reduces to: resolve VOs/enums → build `PartnerProfile` → `Partner.Create(...)` → persist → map.

Not breaking: the API request/response and the created partner's state are unchanged; this is a domain-construction refactor.

## Capabilities

### New Capabilities
- `aggregate-construction`: SRM aggregates are constructed valid from their factory, which takes the full initial attribute set (via a parameter object when the field count warrants it) and enforces construction-time invariants; behavioural methods handle later state transitions, and attribute setters are not used to drive creation.

### Modified Capabilities
<!-- None. partner-management create behavior (Draft status, not approved, required name) is unchanged. -->

## Impact

- **Module `Talim.Erp.Srm`**: `Partner.Create` signature + new `PartnerProfile` (Domain); removed attribute setters; `CreatePartnerCommandHandler` simplified.
- **Tests**: Partner domain tests updated to the new `Create` signature; the "one official account on create" case now exercises construction; handler happy-path tests still green.
- **No API/persistence change**: EF rehydration still uses the private ctor + backing fields; the wire contract is untouched.
- **Follow-up (out of scope)**: `UpdatePartner` slice (reintroduces update-semantics setters); `Contact` is created with the same factory-takes-full-state pattern.
