## Why

Read-only screens display a partner's catalogue values (type, status, risk, countries, languages, program areas, red flags, address country) but the responses only carry codes (`"Ngo"`, `"KE"`, `"AU"`). To show labels the frontend would have to load the catalogues endpoint — which we only want on form screens, not on every consult screen. So the partner **read** responses should carry both the code and the display name for every catalogue field, self-describing, no catalogue fetch needed.

This supersedes the earlier `srm-catalogues` decision that "reads stay code-only" — that stance is reversed for the partner reads here (the catalogues endpoint stays, used by forms; read responses now self-describe).

## What Changes

- Every catalogue field in the partner read responses becomes a `{ code, name }` object (reusing `CatalogueItemResponse`): single-valued fields become one object, list fields become a list of objects.
  - `PartnerResponse`: `partnerType`, `status`, `riskLevel`, `dueDiligenceStatus`, and the arrays `countries`, `languages`, `programAreas`, `recommendedFor`, `cautionFor`, `avoidFor`, `redFlags`; and `address.country`.
  - `PartnerListItemResponse`: `partnerType`, `status`, `riskLevel`.
- Non-catalogue fields are unchanged: `name`, `email`, `phone`, `website`, `mouSigned`, `approvedForNewProjects`, `bankAccounts` (including `currency`, which is a free string, not a catalogue), timestamps.
- The **write** side is unchanged — create/update still send catalogue **codes** (`"KE"`, `"AU"`). Only reads expand (write id / read expanded, standard REST).
- Names come from each catalogue's `DisplayName` (added in `srm-catalogues`); the mapper projects `ICatalogue` → `{ Code, DisplayName }`. No database change.

## Capabilities

### New Capabilities
<!-- none -->

### Modified Capabilities
- `partner-management`: the partner read responses (get-by-id and list) expand every catalogue field to a code + display-name object.

## Impact

- **Backend only.** `PartnerResponse` / `PartnerListItemResponse` / `AddressResponse` catalogue fields retyped to `CatalogueItemResponse`; a `CatalogueRefDto` carries code+name through the application DTO; `PartnerMappers` projects the enums (via `ICatalogue`); tests updated.
- **Breaking read contract:** the shape of every catalogue field changes (`"Ngo"` → `{ "code": "Ngo", "name": "NGO" }`, `["KE"]` → `[{ "code": "KE", "name": "Kenya" }]`, `address.country` → `{ code, name }`). The frontend read types (partner-detail-view, partners-frontend-listing) adapt in a separate change.
- **Supersedes** `srm-catalogues`'s "partner responses stay code-only" — reconcile at archive so the main spec is consistent.
- **Out of scope:** the frontend adaptation; the write/request shape; contacts/projects/campaigns reads (same pattern, later).
