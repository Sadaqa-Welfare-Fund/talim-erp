## Context

Catalogues are `Ardalis.SmartEnum` classes; `.Name` is the persisted + validated + serialised identity (EF `HasConversion(x => x.Name, …)`, `FromName` on read; the enum-list columns store `Select(x => x.Name)`). `Country`/`Language` currently live in `Talim.Erp.Srm.Domain.Enums` with `.Name` = the ISO code. `Address` is a SharedKernel value object with `Country` as a free `string` (column `AddressCountry`, `nvarchar(120)`), only constructed by SRM today. There is no catalogue endpoint; the frontend hardcodes the option lists.

Two prior decisions frame this: keep `.Name` = code (never flip to the label — that would break persistence/validation/serialisation), and no database changes.

## Goals / Non-Goals

**Goals:**
- Every catalogue exposes a stable `Code` and a human `DisplayName` through one contract.
- `Country`/`Language` live where a shared VO can use them.
- `Address.Country` is the `Country` catalogue, not a free string, with no schema migration.
- One endpoint returns all catalogues (SmartEnum-backed, no DB).

**Non-Goals:**
- DB-backed / editable catalogues; localisation; full ISO-3166 Country list; the frontend consumption swap.

## Decisions

**`.Name` stays the code; add `DisplayName`.**
Flipping `Name` to the label would break persistence/validation/serialisation (all key off `Name`). So each catalogue keeps `Name` = code and gains a `DisplayName` property. Constructor shape: `new("AU", "Australia", 36)` where the first arg is the base name (code) and the second is the display label. Non-breaking.

**`ICatalogue` in SharedKernel.**
`interface ICatalogue { string Code { get; } string DisplayName { get; } }` — `Code => Name`. Every catalogue implements it, so the registry/endpoint treat them uniformly and a new catalogue is one registration.

**Move `Country`/`Language` to SharedKernel (`Talim.Erp.SharedKernel.Catalogues`).**
They are universal reference data, and `Address` (SharedKernel) must type-depend on `Country` — a downstream module can't be referenced by SharedKernel, so the enums move down, not the VO up. Members are unchanged (7 countries / 5 languages). SRM imports update to the new namespace (~12 files). The other catalogues (ProgramArea, RedFlag, PartnerType, RiskLevel, PartnerStatus, DueDiligenceStatus) stay in SRM but also gain `DisplayName` + `ICatalogue`.

**`Address.Country`: `string` → `Country`, no migration.**
The EF owned-type mapping changes from a plain string to `HasConversion(c => c.Name, v => Country.FromName(v))`; the column stays `nvarchar(120)` storing the code (`"AU"`), so no schema migration. `Address.Create` takes a `Country` (guard non-null); SRM callers resolve `Country.FromName(request.AddressCountry)`. The create/update requests keep sending the code string; the response keeps serialising the code. A converter change is code-only — verify EF reports no pending migration (add an empty one only if it insists, touching no columns).

**`GET /api/srm/catalogues` — registry-driven, codes + names.**
A registry maps a key (`"country"`, `"language"`, `"programArea"`, …) to that catalogue's `List` projected to `{ code, name }`. The endpoint returns `{ key: [{ code, name }] }` (optionally `?keys=` to filter). Policy `srm.access` — reference data any SRM user may read; read-only, low sensitivity. Lives in SRM and aggregates the shared (Country/Language) + SRM catalogues.

**Reads stay codes.**
Partner responses are unchanged — `countries: ["KE"]`, `address.country: "AU"`. The frontend resolves labels via the catalogue endpoint (separate change). This keeps responses compact and the catalogue endpoint the single label source.

## Risks / Trade-offs

- **Import churn** → moving two enums touches ~12 SRM files (namespace). Mechanical; the build catches every miss.
- **EF thinks the model changed** → the `Address.Country` converter is code-only, but EF's snapshot may want a migration. Verify no schema diff; if EF insists, an empty/no-op migration keeps "no DB change" true.
- **Address country constrained to 7** → an existing stored address country outside the catalogue would fail `FromName` on read. Dev data — verify it's within the set; the user extends the catalogue when needed.
- **Single big change** → the move + Address retype + endpoint land together; a partial apply won't build (all-or-nothing), which is the intended safe unit. Frontend stays separate.
