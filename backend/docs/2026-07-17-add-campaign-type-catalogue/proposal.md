## Why

The Campaign aggregate (next change, `add-campaign-core`) needs a **type** — Fundraising, Awareness, Emergency
Relief, and so on. That is an extensible label an admin curates at runtime, with no domain logic behind it:
by the classification rule the catalogues converged on (`add-red-flag-catalogue` D1), *"an extensible label
with no domain logic belongs in the database"*. Nothing reads a campaign type and decides. So it is a database
catalogue, the same shape as Country, Language, ProgramArea, PartnerType and RedFlag — not a `SmartEnum`.

This change lands the catalogue **first and alone**, so the core change can reference `CampaignTypeId` against a
table that already exists. It is deliberately the smaller, self-contained half of a two-change split: a campaign
cannot be created until a campaign type exists, and that dependency is cleaner to seed and test when the
catalogue stands on its own.

## What Changes

- Add a `CampaignType` **catalogue aggregate** (`Domain/Catalogues/CampaignTypes/`) in the same shape as
  `PartnerType`: `{ Id, Name, IsActive }`, unique name (case-insensitive), private ctor + `Create(name,
  isActive = true)` / `Update(name, isActive)` / `Activate()` / `Deactivate()`.
- Add the **bespoke repository** `ICampaignTypeRepository` / `CampaignTypeRepository` with `ExistsAsync(id)`,
  name-uniqueness lookups and the list query — never a raw `IRepository<T>` in a handler (AGENTS.md rule).
- Add the full editable CRUD: **bulk create (skip-existing, idempotent)**, update (full-replace, name stays
  unique), get by id, list (optional active-state filter) — mirroring `partner-type-catalogue` exactly.
- Gate reads with `srm:catalogues.read` and writes with `srm:catalogues.manage` — the existing catalogue keys,
  already declared in `SrmPermissionManifest`. No new permission key.
- Surface `campaignType` in the aggregated **catalogue directory** (active rows, `{ id, name }`), sourced from
  the table like the other database-backed catalogues.
- Add the `CampaignTypes` table via migration. Local dev DB is wiped freely (no production data), so this is a
  plain additive migration.

## Capabilities

### New Capabilities

- `campaign-type-catalogue`: Manage CampaignType reference data as an editable, database-backed catalogue
  (bulk-create, update, get, list) with a unique name — the same contract as the other catalogues.

### Modified Capabilities

- `catalogue-directory`: The aggregated directory adds a `campaignType` entry, sourced from the CampaignTypes
  table (active rows) as `{ id, name }`. The requirement's enumeration of database-backed catalogues changes.

## Impact

**Code — new (Domain)**
- `Domain/Catalogues/CampaignTypes/Aggregates/CampaignType.cs`

**Code — new (Application)**
- `Application/Contracts/Persistence/ICampaignTypeRepository.cs`
- `Application/DTOs/CampaignTypeDto.cs`
- `Application/Features/CampaignTypes/Mappers/CampaignTypeMappers.cs`
- `Application/Features/CampaignTypes/Commands/{CreateCampaignTypes,UpdateCampaignType}/`
- `Application/Features/CampaignTypes/Queries/{GetCampaignType,ListCampaignTypes}/`

**Code — new (Infrastructure / Api / Contracts)**
- `Infrastructure/Persistence/Configurations/CampaignTypeConfiguration.cs`
- `Infrastructure/Repositories/CampaignTypeRepository.cs`
- `Infrastructure/Persistence/Migrations/<timestamp>_AddCampaignTypes.cs`
- `Api/Endpoints/CampaignTypes/` — bulk-create, update, get, list
- `Shared/Talim.Erp.ApiContracts/Srm/` — routes, requests, response

**Code — modified**
- `Infrastructure/Persistence/SrmDbContext.cs` — `DbSet<CampaignType>`
- `Infrastructure/Extensions/SrmModuleExtensions.cs` — repository registration
- `Api/Endpoints/Catalogues/GetCataloguesEndpoint.cs` — `campaignType` entry + summary text

**Database**
- New `CampaignTypes` table (name unique index, `IsActive`). No existing table altered.

**Out of scope**
- The `Campaign` aggregate itself, its `CampaignTypeId` reference, endpoints and list — all in `add-campaign-core`.
- `DELETE` of a campaign type — retired types are deactivated (`IsActive = false`), never deleted, so they stay
  for historical reference, exactly as PartnerType.
