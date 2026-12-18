import type { CatalogueItem } from '~~/layers/shared/types/catalogue'
import type { ModuleStatistics, StatusBucket } from '~~/layers/shared/types/statistics'
import type { UserRef } from '~~/layers/identity/types/access'

/**
 * An embedded reference on a task read model: id + display name, no `code` (so
 * NOT a `CatalogueItem` — the catalogue-backed fields on a task carry one, these
 * do not).
 *
 * Deliberately a local `TaskRef` rather than a shared `EntityRef`, mirroring
 * `UserRef` (identity) and `ProjectRef` (projects), which state the same choice
 * on the record: each layer owns the shape of the references it reads. Unifying
 * them would reverse a documented decision, not tidy an accident.
 */
export interface TaskRef {
  id: string
  name: string
}

/**
 * A task row, as returned by `GET /api/tasks`.
 *
 * OWNERSHIP IS POLYMORPHIC: EXACTLY ONE of `partner` / `campaign` / `project` /
 * `contact` is non-null, and naming none is refused on create and on update. The
 * four fields are each nullable because three of them are null on every row, not
 * because a task can be unowned. No other read model in the app has a reference
 * whose target type varies per row — `taskOwner()` in `constants/task-owner.ts`
 * collapses the four into one.
 *
 * `isOverdue` and `isBlocked` are COMPUTED BY THE SERVER. Never recompute
 * `isOverdue` from `dueAt`: the client's clock and the server's would disagree,
 * and the row would contradict the filter that selected it.
 */
export interface TaskListItem {
  id: string
  title: string
  description: string | null
  /**
   * A real timestamp, with a time of day — unlike every other date in this app
   * (`startDate`, `endDate`, period windows), which are date-only. Render with
   * `formatDateTime`, not `formatDate`, or the time is silently discarded.
   */
  dueAt: string
  taskType: CatalogueItem | null
  /** `id` is the enum name — Low | Medium | High | Urgent. */
  priority: CatalogueItem | null
  /** `id` is the enum name — Pending | InProgress | Completed | Cancelled. */
  status: CatalogueItem | null
  assignee: TaskRef | null
  isOverdue: boolean
  isBlocked: boolean
  partner: TaskRef | null
  campaign: TaskRef | null
  project: TaskRef | null
  contact: TaskRef | null
  tags: CatalogueItem[]
  createdOnUtc: string
}

/**
 * A single task's full profile, from `GET /api/tasks/{id}`. A superset of the
 * list `TaskListItem`: adds the block provenance, the completion stamp, the
 * cancellation provenance, and the audit columns.
 *
 * TWO EXCEPTION STATES, never both. `isBlocked` and a `Cancelled` status are
 * each banner-worthy, and they are mutually exclusive by a BACKEND INVARIANT
 * rather than by luck: cancelling clears the block, completing is refused while
 * blocked, and a guard on the unblock path freezes that. So a consumer may
 * render one to the exclusion of the other without hiding anything.
 */
export interface TaskDetail extends TaskListItem {
  /** Why the task is blocked. Null when blocked without a reason, or not blocked. */
  blockReason: string | null
  /**
   * Who blocked it, embedded like `assignee` — the name is what lets the banner
   * attribute the act instead of showing a date alone. Null when the backend
   * recorded no actor.
   */
  blockedBy: TaskRef | null
  blockedOnUtc: string | null
  /** Stamped when the task moves to Completed; null otherwise. */
  completedOnUtc: string | null
  cancellationReason: string | null
  /** Who cancelled it, embedded like `blockedBy`. */
  cancelledBy: TaskRef | null
  cancelledOnUtc: string | null
  /**
   * ⚠ A RAW identifier, not a name — the audit interceptor stamps ids and
   * nothing resolves them. Modelled because it is on the wire; NEVER rendered.
   *
   * The Overview footer printed it for a while, on the expectation that a
   * pending backend change would name audit references across every module at
   * once. That change named the actor on the activity trails and left the audit
   * columns raw deliberately, so the wait had no end and the interim position —
   * "render it as given rather than hide it" — had quietly become permanent.
   *
   * `blockedBy` and `cancelledBy` above are the contrast: DOMAIN fields, named
   * by the API because a human is meant to read them. This one names the same
   * person and names them `c0f82899-2915-4877-b2fa-4fa41f8162e8`.
   */
  createdBy: string | null
  lastModifiedOnUtc: string | null
  /** Raw identifier, for the same reason as `createdBy`. Also never rendered. */
  lastModifiedBy: string | null
}

/**
 * The `POST /api/tasks` create body — a FLAT write shape. Reference fields carry
 * ids/enum names, not the embedded `{ id, name }` the read model returns:
 * `priority` is the enum NAME (`Medium`), the rest are GUIDs.
 *
 * THE FOUR OWNER IDS ARE NON-OPTIONAL, all four typed `string | null`, even
 * though the API accepts them omitted. At most one may be non-null. Typing them
 * as required makes a caller that forgets one — or that sets two — fail
 * typecheck rather than discovering it as a 400, the same trick
 * `CreateProjectPayload.managerUserId` uses.
 *
 * `dueAt` carries a TIME, not just a date. A date-only value serialises to
 * midnight, which for any caller east of UTC is already past for most of the
 * working day — a task created "due today" would arrive already overdue, and the
 * server, which computes `isOverdue`, would be right.
 */
export interface CreateTaskPayload {
  title: string
  /** ISO 8601 with a time of day. */
  dueAt: string
  taskTypeId: string
  /** Must be an ACTIVE user — `UserPicker` only lists active ones. */
  assigneeUserId: string
  /** Enum NAME — Low | Medium | High | Urgent. The API defaults to Medium. */
  priority: string
  description: string | null
  partnerId: string | null
  campaignId: string | null
  projectId: string | null
  contactId: string | null
  tagIds: string[]
}

/**
 * Body for `PUT /api/tasks/{id}` — a FULL replace of the editable fields, the
 * same flat shape as the create. Omitted tags clear them; exactly one owner is
 * still required (sending none is rejected, not a detach). Status and the block
 * flag are absent: they move only through their own endpoints.
 */
export type UpdateTaskPayload = CreateTaskPayload

/**
 * One entry in a task's activity trail, from `GET /api/tasks/{id}/activity`.
 *
 * `actor` IS IDENTITY'S `UserRef`, not this layer's `TaskRef`, and the two are
 * the same two fields. `TaskRef` exists because each layer owns the shapes it
 * reads — but the five activity trails carry ONE shape by design, and a local
 * copy here would make this the one that could drift. Identity owns the user
 * resource, which is what its `UserRef` says.
 */
export interface TaskActivityEntry {
  id: string
  /** Created | InProgress | Completed | Cancelled | Blocked | Unblocked. */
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

/** The paged activity envelope — `page` on the response, as elsewhere. */
export interface TaskActivityPage {
  items: TaskActivityEntry[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

/**
 * `GET /api/tasks/statistics` — the figures behind the stats strip. No
 * parameters, and NOT scoped to the caller: the list opens on `scope: 'mine'`
 * while these count the whole organisation, which is why the page states the
 * population beside the strip instead of relying on a tile label.
 *
 * `blocked` AND `overdue` OVERLAP ON PURPOSE. A blocked overdue task is counted
 * by both — it is the most urgent item on the board, not a double count to
 * correct. Never add them, stack them, or present them as parts of a whole.
 *
 * The asymmetry with projects is deliberate and must not be harmonised:
 *
 *     Project.delayed   EXCLUDES paused    a pause is a decision to stop the
 *                                          clock, so nothing is owed
 *     Task.overdue      INCLUDES blocked   an impediment nobody chose; the
 *                                          obligation stands
 *
 * `overdue` is CLOCK-DEPENDENT (`dueAt` passed AND status not in
 * {Completed, Cancelled}), evaluated against the server's clock. Two mounts can
 * legitimately disagree with nothing edited, which makes caching this response
 * wrong rather than merely wasteful. Take the endpoint's number: every row
 * carries the same flag and the list has an `overdueOnly` filter, but a second
 * implementation of a domain predicate diverges on the first edge case.
 *
 * `byOwnerKind` IS A CLOSED AXIS WITH NO BACKING COLUMN. A task hangs off
 * exactly one of four owners — an aggregate invariant over four nullable foreign
 * keys — and the axis is a `CASE` over them, with members, order and names
 * supplied by a type that persists nothing and exists only to provide them.
 * It therefore sums to `total` BY INVARIANT rather than by how the data looks:
 * if it ever sums to less, that is a defect in the aggregate, and the client
 * MUST NOT close the gap with a synthetic "Other" or "Unassigned" bucket.
 *
 * Bucketing by the KIND of owner is legitimate because the kinds are four
 * forever; bucketing by WHICH owner is not, because that grows with the
 * business. Same reason there is no `byAssignee` — and no `assigned` counter
 * either, since the assignee reference is mandatory and the count would always
 * equal `total`.
 */
export interface TaskStatistics extends ModuleStatistics {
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
  /** Tasks blocked right now. Overlaps `overdue` — see above. */
  blocked: number
  /** Tasks past due and not finished, AS OF THE SERVER'S CLOCK. */
  overdue: number

  // ── Partitions: each task in exactly one bucket, sum === total ─────────────
  /** CLOSED — Pending, InProgress, Completed, Cancelled. */
  byStatus: StatusBucket[]
  /** CLOSED — Low, Medium, High, Urgent. */
  byPriority: StatusBucket[]
  /** OPEN — task type catalogue: GUID ids, count-desc, unused types omitted. */
  byType: StatusBucket[]
  /** CLOSED but DERIVED — Partner, Campaign, Project, Contact. See above. */
  byOwnerKind: StatusBucket[]

  // ── Tally: 0..N tags per task, sum relates to NOTHING ──────────────────────
  /**
   * OPEN — tasks per tag. Never divide a bucket by `total`. Note a tag NAMED
   * "Urgent" is not `byPriority[Urgent]`; they are different figures sharing a
   * word, like the two "Primary" figures in contacts.
   */
  withTag: StatusBucket[]
}

/**
 * The paged envelope. Requests take `pageNumber` while the response names it
 * `page` — the same asymmetry every other list in this app carries.
 */
export interface TaskPage {
  items: TaskListItem[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

/**
 * The tasks query, modelling the endpoint's FULL filter set — INCLUDING the four
 * owner arrays and `assigneeUserIds`, which the standalone `/tasks` page does not
 * expose.
 *
 * That is deliberate, not an oversight. The owner filters answer "tasks on this
 * partner", a question the task panels embedded in partner/campaign/project/
 * contact detail pages answer better and more directly. Modelling them here means
 * those panels drive this store without reshaping it — the same thing
 * `ProjectsListParams` does with filters its own UI never renders.
 *
 * `assigneeUserIds` IS used by the page, but only through the scope control,
 * which sends the caller's own id as the sole entry.
 */
export interface TasksListParams {
  /** Substring over the title, case-insensitive. */
  search?: string
  /** Enum NAME — Pending | InProgress | Completed | Cancelled. */
  status?: string
  /** Enum NAME — Low | Medium | High | Urgent. */
  priority?: string
  /** Tri-state: omit for "either", `true`/`false` are both real queries. */
  blocked?: boolean
  /** Narrows only when `true`; `false` is the absence of the filter. */
  overdueOnly?: boolean
  assigneeUserIds?: string[]
  taskTypeIds?: string[]
  /** AND — a task must carry every selected tag. Unlike the other arrays. */
  tagIds?: string[]
  partnerIds?: string[]
  campaignIds?: string[]
  projectIds?: string[]
  contactIds?: string[]
  /**
   * A DATE, `YYYY-MM-DD` — not a timestamp. The endpoint binds these as
   * `DateOnly` and 400s on anything carrying a time. Build them with
   * `useAppFormatters().toIsoDate()`, which reads the LOCAL day; `toISOString()`
   * reports the UTC one and slides the window a day back for callers east of
   * UTC. Both bounds are inclusive, so from === to is a single day.
   */
  dueFrom?: string
  /** A DATE, `YYYY-MM-DD`, inclusive. See `dueFrom`. */
  dueTo?: string
  pageNumber: number
  pageSize: number
}
