import type { UserRef } from '~~/layers/identity/types/access'
import type { CatalogueItem } from '~~/layers/shared/types/catalogue'
import type { ModuleStatistics, StatusBucket } from '~~/layers/shared/types/statistics'

/**
 * A project, as returned by `GET /api/projects`.
 *
 * `code` (e.g. `2026-RAM-YEM-01`) is the identifier people quote out loud; the
 * title is its description. Results are ordered by `code` ascending, which the
 * endpoint does not let you change.
 *
 * `isPaused` / `isDelayed` are ORTHOGONAL to `status` — a Draft project can be
 * either — so they are separate booleans rather than status values.
 */
/**
 * An embedded reference on a project read model: id + display name, no `code`
 * (so NOT a `CatalogueItem`). The backend now returns campaign/partner with
 * their names rather than bare ids.
 */
export interface ProjectRef {
  id: string
  name: string
}

export interface Project {
  id: string
  code: string
  year: number
  title: string
  projectType: CatalogueItem | null
  /**
   * The project's campaign. Nullable on the READ model only as defensiveness:
   * `campaignId` is REQUIRED on create, so a project without one should not
   * exist. The forms already require it.
   */
  campaign: ProjectRef | null
  /** The owning partner — always present. */
  partner: ProjectRef
  /**
   * The accountable manager, embedded with their name. Null means "not yet
   * assigned" — every project predating the picker. Reads embed it; the write
   * payloads keep the flat `managerUserId`.
   */
  manager: UserRef | null
  country: CatalogueItem | null
  /** `id` is the enum name — Low | Medium | High | Urgent. */
  priority: CatalogueItem | null
  /** `id` is the enum name — Draft | Proposal | Planned | InProgress | Completed | Rejected | Cancelled. */
  status: CatalogueItem | null
  isPaused: boolean
  isDelayed: boolean
  startDate: string | null
  /**
   * Null when the project has no planned end. Read together with `isOngoing`:
   * this is absent-because-open, not absent-because-unrecorded, and must not
   * render as the placeholder used for missing values.
   */
  endDate: string | null
  isOngoing: boolean
  createdOnUtc: string
}

/**
 * The paged envelope. Requests take `pageNumber` while the response names it
 * `page` — the same asymmetry every other list in this app carries.
 */
export interface ProjectPage {
  items: Project[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

/**
 * `GET /api/projects/statistics` — the figures behind the stats strip. No
 * parameters; see `ModuleStatistics` for the shared rules.
 *
 * TWO OF THESE FIELDS ARE SUMS, NOT COUNTS, and they are not in the same unit as
 * `total`. `total: 120` is projects; `beneficiaries: 45000` is PEOPLE. Never
 * subtract, complement, or take a percentage of one against the other — the only
 * meaningful operation across the two is DIVISION, `beneficiaries / total`, a
 * per-project average that holds precisely because a project with no value
 * contributes 0 to the sum instead of dropping out of the denominator.
 *
 * `beneficiaries` is people. A hypothetical `beneficiaryCount` would be "how
 * many projects have beneficiaries recorded" — a different fact, and an easy one
 * to confuse with this.
 *
 * `delayed` IS CLOCK-DEPENDENT — the only figure in this capability that is not
 * a function of stored data alone:
 *
 *     end date passed  AND  status not in {Completed, Rejected, Cancelled}
 *                      AND  not paused
 *
 * No end date means never delayed; a pause freezes the clock. The instant comes
 * from the server, so two callers agree with each other but the same caller can
 * see a different number tomorrow with nothing edited. That is correct, not
 * drift — and it is why caching this response would be wrong rather than merely
 * unnecessary. Do NOT recount it from the loaded rows: `isDelayed` is on every
 * row, but a second implementation of a domain predicate diverges on the edges.
 *
 * `paused` sits BESIDE `byStatus`, never inside it. Pause is orthogonal — a
 * paused project keeps its status, so an InProgress paused project is counted in
 * both — exactly as `Project.isPaused` is documented above and as the list
 * renders it (a quiet flag beside the status chip, not a chip).
 *
 * NO `byCampaign` AND NO `byPartner`, not even as a counter. An aggregate is
 * never an axis domain, and both references are MANDATORY here — a
 * `linkedToCampaign` counter would read 120 of 120 in every environment forever.
 * Contacts publish `linkedToPartner` only because a contact may be standalone;
 * the deciding factor is the reference's nullability.
 */
export interface ProjectStatistics extends ModuleStatistics {
  /**
   * The instant the SERVER read its clock, and the single instant every
   * clock-dependent figure here was counted against.
   *
   * ON THESE TWO STATISTICS AND NOT ON `ModuleStatistics`, deliberately: only
   * projects and tasks publish it, because only they carry a figure that
   * depends on when you ask (`delayed`, `overdue`). Putting it on the shared
   * base would declare it for six endpoints that never send it.
   */
  generatedAt: string
  /** Projects with the pause flag set. Orthogonal to status — see above. */
  paused: number
  /** Projects late AS OF THE SERVER'S CLOCK. See the clock note above. */
  delayed: number
  /** SUM of beneficiary counts — PEOPLE, not projects. Nulls counted as 0. */
  beneficiaries: number
  /** SUM of target quantities — deliverable units, not projects. Nulls as 0. */
  targetQuantity: number

  // ── Partitions: each project in exactly one bucket, sum === total ──────────
  /** CLOSED — Draft, Proposal, Planned, InProgress, Completed, Rejected, Cancelled. */
  byStatus: StatusBucket[]
  /** CLOSED — Low, Medium, High, Urgent. */
  byPriority: StatusBucket[]
  /** OPEN — project type catalogue: GUID ids, count-desc, unused types omitted. */
  byType: StatusBucket[]
  /** OPEN — country catalogue. A PARTITION: a project has exactly one country. */
  byCountry: StatusBucket[]

  // No tally: every reference on a project is to-one. First module like that.
}

/**
 * A single project's full profile, from `GET /api/projects/{id}`. A superset of
 * the list `Project`: adds the description, region, the financial pair (currency
 * + base exchange rate — there is NO monetary amount on this response), the
 * pause provenance, the impact figures, and the audit columns.
 *
 * The manager is INHERITED from `Project` as the embedded `manager` ref — it
 * carries a name, so the header renders it and the form seeds the picker from it
 * with no directory lookup.
 */
export interface ProjectDetail extends Project {
  description: string | null
  /**
   * The project's city, or null. A CATALOGUE REFERENCE parented under the
   * project's country.
   *
   * It replaced a free-text `region`, and the swap was invisible for a while:
   * `region` simply stopped being returned, so it read `undefined` forever and
   * the detail header's location line quietly degraded to the country alone.
   * Nothing threw, because a field that is merely absent looks the same as a
   * field that is null.
   */
  city: CatalogueItem | null
  currency: CatalogueItem | null
  exchangeRateToBase: number
  pauseReason: string | null
  /**
   * Who paused it, embedded like `manager` — the name is what lets the paused
   * banner attribute the act instead of showing a date alone. Null when the
   * backend recorded no actor.
   */
  pausedBy: UserRef | null
  pausedOnUtc: string | null
  /**
   * Both OPTIONAL on the write and cleared when omitted, so a row that has
   * never carried them comes back null.
   */
  targetQty: number | null
  beneficiaryCount: number | null
  /** The tags this project carries, by name. Retired tags it already held still appear. */
  tags: CatalogueItem[]
  createdBy: string | null
  lastModifiedOnUtc: string | null
  lastModifiedBy: string | null
}

/**
 * The `POST /api/projects` create body — a FLAT write shape. Reference fields
 * carry ids/enum names, not the embedded `{ id, name }` the read model returns:
 * `priority` is the enum NAME (`High`), the rest are GUIDs. Only status and code
 * are server-owned and never sent; `campaignId` and `endDate` are nullable (no
 * campaign, or an ongoing project with no end).
 *
 * `managerUserId` is the selected user's LOCAL id (from `UserPicker`). It is
 * non-optional here even though the API accepts null: the form requires a manager,
 * and typing it as required makes the quick-create modal fail typecheck rather than
 * silently create manager-less projects.
 */
export interface CreateProjectPayload {
  title: string
  year: number
  projectTypeId: string
  campaignId: string | null
  partnerId: string
  countryId: string
  startDate: string
  endDate: string | null
  priority: string
  isOngoing: boolean
  currencyId: string
  exchangeRateToBase: number
  /**
   * OPTIONAL, and checked against `countryId`: a city of another country is a
   * 400 naming `CityId`. There is no free-text region field anymore.
   */
  cityId: string | null
  description: string
  managerUserId: string
  targetQty: number
  beneficiaryCount: number
  /** The project's tags. Each must exist; a retired tag is refused. Max 50. */
  tagIds?: string[]
}

/**
 * The `PUT /api/projects/{id}` body — a FULL REPLACE of the editable "detail
 * slice", which is SMALLER than create: year, project type, campaign, country,
 * currency, exchange rate, code, and status are NOT accepted (immutable via PUT,
 * or changed through dedicated endpoints).
 *
 * Full replace means an omitted optional field is CLEARED — so every editable
 * field is sent every time. `managerUserId` is now a real control (`UserPicker`)
 * rather than a value carried through blind. `priority` is always sent,
 * neutralising a handler-side quirk where an omitted priority would instead be kept.
 */
export interface UpdateProjectPayload {
  title: string
  partnerId: string
  startDate: string
  endDate: string | null
  isOngoing: boolean
  priority: string
  /**
   * OPTIONAL, and FULL REPLACE: omitting it CLEARS the city. Checked against
   * the loaded project's immutable country, not against a request field.
   *
   * The clearing is why this must always be sent. While the form did not know
   * the field existed, every edit erased the city silently, on a screen that
   * never showed it.
   */
  cityId: string | null
  description: string | null
  managerUserId: string | null
  targetQty: number | null
  beneficiaryCount: number | null
  /** FULL REPLACE like the rest: omitting it clears every tag the project holds. */
  tagIds: string[]
}

/** One entry in a project's audit trail, from `GET /api/projects/{id}/activity`.
 *
 * Attribution comes from `actor`, never from `createdBy` — see
 * `PartnerActivityEntry`, where the distinction is written out. */
export interface ProjectActivityEntry {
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

/** One status transition, from `GET /api/projects/{id}/lifecycle`. `status` is
 * a `ProjectStatusCode`, or `Created` for Draft. */
export interface ProjectLifecycleEntry {
  status: string
  occurredOnUtc: string
  actor: UserRef | null
}

/** A project's status transitions, oldest first, and the full rejection and
 * cancellation reasons (the audit trail's copies are cut at 500 characters). */
export interface ProjectLifecycle {
  entries: ProjectLifecycleEntry[]
  rejectionReason: string | null
  cancellationReason: string | null
}

/** The paged audit envelope — `page` on the response, as elsewhere. */
export interface ProjectActivityPage {
  items: ProjectActivityEntry[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

/**
 * The projects query, modelling the endpoint's FULL filter set even though the
 * partner tab drives only `partnerIds` and `status` — so the standalone
 * `/projects` page can add filters without reshaping the store.
 *
 * Array filters go over the wire as repeated keys (`?partnerIds=a&partnerIds=b`),
 * which is what ofetch emits for arrays. Comma-joining does not bind.
 *
 * `status` and `priority` take the enum NAME, case-insensitively: `InProgress`
 * binds, `"In Progress"` returns 400. An unparseable value is a validation
 * error rather than an ignored filter, so an unset filter must be omitted
 * entirely rather than sent empty.
 *
 * `from` / `to` are period-OVERLAP, not a creation range: a project matches
 * when its period crosses the window.
 */
export interface ProjectsListParams {
  partnerIds?: string[]
  campaignIds?: string[]
  countryIds?: string[]
  projectTypeIds?: string[]
  status?: string
  priority?: string
  /** Substring match over code or title. */
  search?: string
  /**
   * A DATE, `YYYY-MM-DD` — not a timestamp; the endpoint binds `DateOnly` and
   * 400s on a time component. Use `useAppFormatters().toIsoDate()`, never
   * `toISOString()`. Matches projects whose end is open or falls on/after this.
   */
  from?: string
  /** A DATE, `YYYY-MM-DD`. Matches projects starting on/before this. */
  to?: string
  /** AND: a project must carry every listed tag. Max 50. */
  tagIds?: string[]
  pageNumber: number
  pageSize: number
}
