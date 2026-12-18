## Why

The SRM catalogues (Country, Language, PartnerType, RiskLevel, ProgramArea, RedFlag, PartnerStatus, DueDiligenceStatus) are code-only SmartEnums whose `Name` is the stable code (e.g. `AU`, `en`, `WaterSanitation`). The frontend has to hardcode a parallel code→label map to display them, which drifts from the backend. And `Address.Country` is a free string, so a partner's address country isn't constrained to the catalogue. We want one backend source of truth: every catalogue carries a display label, `Address.Country` becomes the `Country` catalogue, and a single endpoint returns all catalogues so the frontend stops hardcoding.

## What Changes

- Add an `ICatalogue` contract in SharedKernel (`Code` = the SmartEnum name, `DisplayName` = the label) and give every SRM catalogue a `DisplayName` (e.g. `Ngo` → "NGO", `WaterSanitation` → "Water Sanitation", `AU` → "Australia").
- Move `Country` and `Language` from `Talim.Erp.Srm.Domain.Enums` to SharedKernel (`Talim.Erp.SharedKernel.Catalogues`) — they are universal reference data, and `Address` (a SharedKernel value object) needs to type-depend on `Country`. Keep the existing members (7 countries, 5 languages); the user extends later.
- Change `Address.Country` from `string` to the `Country` enum. Persistence is unchanged (the column keeps storing `Country.Name`, e.g. `"AU"`) — **no schema migration**.
- Add a read-only endpoint `GET /api/srm/catalogues` (policy `srm.access`) returning every catalogue as `{ key: [{ code, name }] }`, driven by a registry so adding a catalogue is one registration.
- Reads stay compact: partner responses keep returning **codes** (`countries: ["KE"]`, `address.country: "AU"`); the frontend resolves names via the catalogue endpoint (a separate frontend change).

## Capabilities

### New Capabilities
- `srm-catalogues`: catalogue reference data exposed with stable codes + display names, `Address.Country` constrained to the Country catalogue, and a single endpoint returning all catalogues (no database — SmartEnum-backed).

### Modified Capabilities
<!-- none at the spec level — partner create/get keep their behaviour; address.country simply becomes catalogue-constrained, covered by the new capability -->

## Impact

- **Backend only.** `ICatalogue` + moved `Country`/`Language` (namespace change → import updates across ~12 SRM files); `DisplayName` on all catalogues; `Address` VO typed to `Country`; a catalogue registry + `GET /api/srm/catalogues` endpoint. No DB migration (the address-country column and stored values are unchanged).
- **Contract:** partner responses are unchanged (still codes). Only the new catalogues endpoint is added. `address.country` still serialises as the code.
- **Constraint tightening:** `Address.Country` now must be a known `Country` (currently the 7-member set) — an address country outside the catalogue is rejected. Existing stored address countries must be within the catalogue (dev data).
- **Frontend (separate, later):** replace the hardcoded `partner-catalogues.ts` with a `useCatalogues()` composable fed by the endpoint (dropdown options + display labels).
- **Out of scope:** DB-backed / admin-managed catalogues (TIER 2); localisation of display names; expanding the Country list to full ISO-3166; the frontend consumption change.
