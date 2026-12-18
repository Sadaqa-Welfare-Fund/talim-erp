import type { UserRef } from '~~/layers/identity/types/access'
import type { CatalogueItem } from '~~/layers/shared/types/catalogue'
import type { ModuleStatistics, StatusBucket } from '~~/layers/shared/types/statistics'

/**
 * A campaign, as returned by `GET /api/campaigns`.
 *
 * `campaignType` and `status` are catalogue objects (`{id,name,code}`): the
 * status `id` is the SmartEnum name (`Draft`, `Active`, …), the type `id` a GUID.
 *
 * `manager` is an EMBEDDED ref carrying the name, so the list and the detail
 * header render it directly — no directory lookup. Note the read/write
 * asymmetry: reads give `manager: { id, name }`, both write payloads take a flat
 * `managerUserId`. Same shape `Contact` already carries between `partner` and
 * `partnerId`; the two names are the same data, not different fields.
 */
export interface CampaignListItem {
  id: string
  name: string
  campaignType: CatalogueItem
  startDate: string
  endDate: string
  status: CatalogueItem
  /** Null means "not yet assigned" — every campaign predating the picker. */
  manager: UserRef | null
  createdOnUtc: string
}

/**
 * `GET /api/campaigns/statistics` — the module's status breakdown.
 *
 * Campaigns publish exactly one axis, and it is CLOSED: all five statuses in
 * SmartEnum order, zeros included, so `total === sum(byStatus[].count)`. The
 * endpoint takes no parameters; see `ModuleStatistics` for the shared rules.
 */
export interface CampaignStatistics extends ModuleStatistics {
  byStatus: StatusBucket[]
}

/** The paged envelope — `page` on the response, as elsewhere. */
export interface CampaignsPage {
  items: CampaignListItem[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

/**
 * A single campaign's full profile, from `GET /api/campaigns/{id}`. A superset
 * of the list item: adds `description` and the created/modified audit columns.
 */
export interface CampaignDetail extends CampaignListItem {
  description: string | null
  /** The tags this campaign carries, by name. Retired tags it already held still appear. */
  tags: CatalogueItem[]
  createdBy: string | null
  lastModifiedOnUtc: string | null
  lastModifiedBy: string | null
}

/** One entry in a campaign's audit trail, from `GET /api/campaigns/{id}/activity`.
 *
 * Attribution comes from `actor`, never from `createdBy` — see
 * `PartnerActivityEntry`, where the distinction is written out. */
export interface CampaignActivityEntry {
  id: string
  action: string
  description: string
  occurredOnUtc: string

  /**
   * WHO PERFORMED THE ACT, named. `null` on entries recorded before the backend
   * began resolving it — nobody knows who did those, and the API says so by
   * sending null rather than by guessing.
   */
  actor: UserRef | null
  /**
   * The audit column: the same user's BARE identifier, stamped by an
   * interceptor. Modelled because it is on the wire, and never rendered —
   * `actor` above answers the same question with a name, and this one answers
   * it with a GUID on the single screen whose job is naming people.
   */
  createdBy: string | null
}

/** The paged audit envelope — `page` on the response. */
export interface CampaignActivityPage {
  items: CampaignActivityEntry[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

/**
 * The `PUT /api/campaigns/{id}` body — a FULL REPLACE. Deliberately OMITS
 * `status`: status changes only through the status endpoint, and echoing a read
 * status back on update would silently revive state. `managerUserId` is the
 * selected user's LOCAL id (from `UserPicker`) and stays FLAT even though the
 * read model now embeds `manager`; the contract still allows null, but
 * `CampaignForm` requires one.
 */
export interface UpdateCampaignPayload {
  name: string
  campaignTypeId: string
  startDate: string
  endDate: string
  description: string | null
  managerUserId: string | null
  /** FULL REPLACE like the rest: omitting it clears every tag the campaign holds. */
  tagIds: string[]
}

/**
 * The `POST /api/campaigns` create body. Same fields as update plus `status`,
 * which is settable only at birth (Draft or Active; edit changes it through the
 * status endpoint). `managerUserId` is the selected user's LOCAL id — flat here,
 * embedded as `manager` on the way back; the contract still allows null, but
 * `CampaignForm` requires one.
 */
export interface CreateCampaignPayload {
  name: string
  campaignTypeId: string
  startDate: string
  endDate: string
  description: string | null
  managerUserId: string | null
  /** The campaign's tags. Each must exist; a retired tag is refused. Max 50. */
  tagIds?: string[]
  status: string
}
