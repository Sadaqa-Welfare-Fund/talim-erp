## Why

SRM has partners and their contacts, but no way to describe the **work** — the campaigns those partners run.
A campaign is the third aggregate of the domain: a named, time-boxed initiative of a given type, moving through
a lifecycle from draft to completed. It is the umbrella future Projects will hang under (1:N, `Project.CampaignId`),
though Projects do not exist yet.

`add-campaign-type-catalogue` landed the type catalogue this change references. With it in place, a campaign can
carry `CampaignTypeId` as a validated reference-by-id, the same way a contact carries its country.

## What Changes

- **Add the `Campaign` aggregate** (`Domain/Campaigns/Aggregates/Campaign.cs`) — its own aggregate root, in the
  Contact mould: private ctor + static `Create` factory taking the required core, focused setters for the rest,
  a guarded state machine, `RegisterDomainEvent` on creation.
- **Fields**: `Name`, `Description?`, `CampaignTypeId` (required, scalar FK), `Period` (a `CampaignPeriod` value
  object over `StartDate`/`EndDate`, both required), `Status` (`CampaignStatus` SmartEnum), `ManagerUserId?`
  (a bare `Guid?`, no FK, no validation — users are not built yet).
- **A `CampaignPeriod` value object** (`Domain/Campaigns/ValueObjects/`) with `TryCreate` (validator) / `Create`
  (mapper, throws), carrying the single rule `StartDate <= EndDate`, written once inside the VO.
- **A five-state guarded lifecycle** — `Draft → Planned → Active → Completed`, plus `Archived`, with `Archive`
  reachable from any non-archived state and `Restore`/`Reopen` back to `Active`. Modelled exactly on
  `PartnerStatus`: a `SmartEnum` persisted by name, transitions guarded in the aggregate, moved through a
  dedicated `PUT /{id}/status` endpoint. **Archive carries no cross-aggregate rule** — a campaign is archivable
  regardless of any (future) projects.
- **The bespoke repository** `ICampaignRepository` / `CampaignRepository` — `GetByIdAsync` suffices (a campaign
  holds no collections, so there is nothing to eager-load), plus the list query.
- **Five features and five endpoints**: `POST /api/campaigns`, `GET /api/campaigns/{id}`, `GET /api/campaigns`
  (search, status, campaign types, date overlap, include-archived, paged), `PUT /api/campaigns/{id}` (full
  replace, status excluded) and `PUT /api/campaigns/{id}/status` (the guarded transition).
- **Two permission keys**: `srm:campaigns.read` and `srm:campaigns.manage`, declared in `SrmPermissionManifest` —
  without which `PermissionKeyConsistencyTests` fails.
- **Surface `campaignStatus`** through the catalogue directory (`SmartEnum`-sourced, `{ id, name }`, no table).
- **The `Campaigns` table** via migration, with the period mapped as two indexed scalar columns (`OwnsOne`), not
  jsonb, so the list can filter by date.

## Capabilities

### New Capabilities

- `campaign-persistence`: How a Campaign is stored — the table and columns, the scalar FK behind its type
  reference, the two indexed date columns behind its period value object, and how the `CampaignStatus` SmartEnum
  round-trips by name.
- `campaign-api`: The campaign endpoints and their contracts — creating, reading, listing, full-replace editing
  and the guarded lifecycle transition; the permissions each requires; which fields a create accepts versus an
  update; and the list's filters.

### Modified Capabilities

- `catalogue-directory`: The directory adds a `campaignStatus` entry, sourced from the `CampaignStatus`
  SmartEnum as `{ id, name }`. The requirement's enumeration of SmartEnum-sourced catalogues changes.

## Impact

**Code — new (Domain)**
- `Domain/Campaigns/Aggregates/Campaign.cs`
- `Domain/Campaigns/Enums/CampaignStatus.cs`
- `Domain/Campaigns/ValueObjects/CampaignPeriod.cs`
- `Domain/Campaigns/Events/CampaignCreatedDomainEvent.cs` + its `INotificationHandler`

**Code — new (Application)**
- `Application/Contracts/Persistence/ICampaignRepository.cs`
- `Application/DTOs/CampaignDto.cs`, `CampaignListItemDto.cs`
- `Application/Features/Campaigns/Mappers/` — `CampaignMappers`, the campaign-type name resolver
- `Application/Features/Campaigns/Commands/{CreateCampaign,UpdateCampaign,ChangeCampaignStatus}/`
- `Application/Features/Campaigns/Queries/{GetCampaign,ListCampaigns}/` + `CampaignsListSpecification`

**Code — new (Infrastructure / Api / Contracts)**
- `Infrastructure/Persistence/Configurations/CampaignConfiguration.cs`
- `Infrastructure/Repositories/CampaignRepository.cs`
- `Infrastructure/Persistence/Migrations/<timestamp>_AddCampaigns.cs`
- `Api/Endpoints/Campaigns/` — five endpoints
- `Shared/Talim.Erp.ApiContracts/Srm/` — routes, requests, responses

**Code — modified**
- `Infrastructure/Persistence/SrmDbContext.cs` — `DbSet<Campaign>`
- `Infrastructure/Extensions/SrmModuleExtensions.cs` — repository + resolver registration
- `Infrastructure/Authorization/SrmPermissions.cs` + `SrmPermissionManifest.cs` — the two campaign keys
- `Api/Endpoints/Catalogues/GetCataloguesEndpoint.cs` — `campaignStatus` entry + summary text

**Database**
- New `Campaigns` table: a scalar FK to `CampaignTypes`, `StartDate`/`EndDate` as two indexed columns, indexes
  on `Name`, `Status`, `CampaignTypeId`. No existing table altered.

**Depends on**
- `add-campaign-type-catalogue` — a campaign references a campaign type by id; that table must exist first, and
  a campaign type must be seeded before a campaign can be created.

**Out of scope**
- **Projects.** The 1:N `Project.CampaignId` link, and any rule coupling a campaign's lifecycle to its projects
  (e.g. "cannot archive with an open project"). Archive is unconditional here; a guard is additive later. See
  the design.
- **`ManagerUserId` validation.** It is a bare `Guid?` until the Identity module ships; nothing checks it exists.
- `DELETE /api/campaigns/{id}` — not requested; archiving is the retire path.
