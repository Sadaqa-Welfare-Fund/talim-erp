## Context

`Partner.Create(name, nowUtc, partnerType?)` returns a Draft partner with only the name/type set; `CreatePartnerCommandHandler` then calls `SetContact`, `SetAddress`, `SetRiskLevel`, `SetRecommendation`, `SetProgramAreas`, `SetCountries`, `SetLanguages`, `SetRedFlags` (8 attribute setters) plus `AddBankAccount` in a loop. Grep confirms those attribute setters have exactly one caller — the create handler — and there is no `UpdatePartner`. The behavioural methods (`ApproveForNewProjects`, `SignMou`, `SetDueDiligenceStatus`, `AddBankAccount`, `Rename`, `SetPrimaryContact`) have no callers yet.

Reference repo: `Asset.Create(tag, categoryId, officeId, canBeAssignedToEmployee, serial?, model?, cost?, currency?, warrantyEnd?, supplierId?)` takes the full initial state (~10 params); `Supplier.Create(name, Address?)` likewise. Its setters are reserved for loose FKs (`SetSupplier`) and its behavioural methods for transitions (`Assign`, `Transfer`, `Retire`). So sadaqa constructs valid-on-birth; sadaqa's Partner diverges. `Partner` has ~13 attributes incl. 7 collections, so a flat factory would be unwieldy — a parameter object keeps the signature sane.

## Goals / Non-Goals

**Goals:**
- `Partner` valid the moment it exists: `Create` takes the full initial attribute set.
- Construction-time enforcement of the bank-account "one official account" invariant.
- Remove the create-only attribute setters; keep behavioural methods.
- No change to the API contract, persistence, or the created partner's state.

**Non-Goals:**
- `UpdatePartner` (future slice; reintroduces setters/methods with update semantics).
- Changing behavioural methods or the loose-FK `SetPrimaryContact`.
- Applying to `Contact` here (it will follow the same pattern when reintroduced).

## Decisions

- **`PartnerProfile` parameter object (Domain).** A `record` carrying the initial attributes as domain types: `PartnerType?`, `EmailAddress?`, `PhoneNumber?`, `string? Website`, `Address?`, `RiskLevel?`, `string? RecommendationSummary`, and `IEnumerable<...>` for `Countries`/`Languages`/`ProgramAreas`/`RecommendedFor`/`CautionFor`/`AvoidFor`/`RedFlags`, plus `IEnumerable<BankAccount>? BankAccounts`. `Create(string name, DateTimeOffset nowUtc, PartnerProfile profile)`. *Alternative rejected:* a flat ~15-param factory — unreadable with 7 collections. *Alternative rejected:* keep `Create(name)` + setters — the diverging, partial-init status quo.
- **Factory applies everything + invariants.** `Create` sets scalars/VOs, replaces the collections (reusing the existing dedupe), and adds bank accounts through the same path that enforces "one official account", so the invariant holds at construction. The private ctor keeps setting `Status = Draft`, `DueDiligenceStatus = NotStarted`, `MouSigned = false`, `ApprovedForNewProjects = false`.
- **Remove create-only attribute setters** (`SetContact`, `SetAddress`, `SetRiskLevel`, `SetRecommendation`, `SetProgramAreas`, `SetCountries`, `SetLanguages`, `SetRedFlags`, `SetPartnerType`). They had a single caller and no update path; YAGNI until `UpdatePartner`. Keep `Replace<T>` as a private helper used by the factory.
- **Keep behavioural methods** (`ApproveForNewProjects`/`RevokeApprovalForNewProjects`, `SignMou`, `SetDueDiligenceStatus`, `AddBankAccount`, `Rename`, `SetPrimaryContact`). `SetPrimaryContact` is a loose FK, analogous to sadaqa's `SetSupplier` — stays.
- **Handler maps → constructs.** `CreatePartnerCommandHandler` resolves VOs/enums (unchanged), builds a `PartnerProfile`, calls `Create`, persists, maps. No setter loop.
- **EF untouched.** Rehydration still uses the private parameterless ctor + backing fields; `Create` is a write-path-only concern.

## Risks / Trade-offs

- `PartnerProfile` adds a domain type (~14 members) → justified by Partner's field count; keeps `Create` readable and is the documented pattern for future aggregates.
- Removing setters is a breaking change to the domain API surface → internal only (single caller); reintroduced with update semantics when `UpdatePartner` lands.
- Partner domain tests that mutate via setters must move to constructing through `Create`/`PartnerProfile` → mechanical update.

## Migration Plan

1. Add `PartnerProfile` record (Domain/Aggregates or Domain/ValueObjects).
2. Change `Partner.Create` to take `PartnerProfile`; apply scalars/VOs/collections + bank-account invariant inside it; keep the private ctor defaults.
3. Remove the create-only attribute setters; keep `Replace<T>` private.
4. Update `CreatePartnerCommandHandler` to build a `PartnerProfile` and call `Create` (drop the setter loop; keep the bank-account resolution).
5. Update Partner domain tests to construct via `Create`/`PartnerProfile`; keep the "one official account" test (now at construction).
6. Build clean + Partner suites green.
7. Rollback: restore `Create(name,...)` + the setters and the handler's setter loop — internal, no contract/persistence change.

## Open Questions

- Where `PartnerProfile` lives (`Domain/Aggregates` vs `Domain/ValueObjects`) — minor; decide during apply. It is a construction input, not a persisted VO.
