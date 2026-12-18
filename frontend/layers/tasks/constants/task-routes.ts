/**
 * Task API routes. `useApi()` prefixes `/api/proxy`, so `list` resolves to
 * `${gateway}/api/tasks`.
 */
export const TASK_ROUTES = {
  /**
   * Paged tasks list, ordered by `dueAt` ASCENDING. The endpoint accepts no sort
   * parameter, so the table offers no sortable columns.
   *
   * Filters, all optional:
   *   search
   *       Substring over the title, case-insensitive.
   *   status / priority
   *       The enum NAME (`InProgress`, `Urgent`), case-insensitive. An
   *       unparseable value is a 400, NOT an ignored filter — so an unset
   *       filter must be omitted rather than sent empty.
   *   assigneeUserIds / taskTypeIds / partnerIds / campaignIds / projectIds /
   *   contactIds
   *       Guid arrays combined with OR (each is a scalar column on the row).
   *   tagIds
   *       Guid array combined with AND — a task must carry EVERY selected tag.
   *       The lone odd one out, because tags live in a link table.
   *   blocked
   *       Tri-state on the wire: omitted means "either", `true` and `false` are
   *       both real queries.
   *   overdueOnly
   *       Narrows only when `true`; `false` is the absence of the filter.
   *   liveOnly
   *       Pending or In progress — the list's "Open" default. Narrows only when
   *       `true`; with a terminal `status` it matches nothing.
   *   dueFrom / dueTo
   *       ISO 8601, independently optional.
   *
   * Arrays bind either repeated (`?tagIds=a&tagIds=b`) or comma-joined. ofetch
   * emits the repeated form for arrays already, so they are passed through as-is.
   *
   * Pagination is validated, as it is on every list in this contract:
   * `pageNumber` >= 1 and `pageSize` within 1..100, or the request is a 400.
   */
  list: '/api/tasks',
  /**
   * Board figures for the stats strip. Takes NO query parameters — it always
   * describes every task in the organisation, and in particular it is NOT scoped
   * to the caller even though the list defaults to `scope: 'mine'`. The list's
   * fifteen filters are silently IGNORED here (unknown keys are not validated),
   * which is why none should be sent. Same permission as the list,
   * `srm:tasks.read`.
   */
  statistics: '/api/tasks/statistics',
  /**
   * A single task's full profile — the list row plus the block provenance, the
   * completion stamp, the cancellation provenance, and the audit columns.
   */
  get: (id: string) => `/api/tasks/${id}`,
  /**
   * Paged activity trail, newest first. Takes `pageNumber`/`pageSize` (1..100).
   *
   * A NON-EXISTENT task returns 200 with an empty page rather than 404: the log
   * is a separate aggregate with no foreign key, so there is no task to miss on
   * this side of the query.
   */
  activity: (id: string) => `/api/tasks/${id}/activity`,
  /**
   * Full-replace edit. PUT the flat write shape (`UpdateTaskPayload`); returns
   * the full task. Never moves status or the block flag.
   */
  update: (id: string) => `/api/tasks/${id}`,
  /**
   * Status router. PUT `{ status, reason? }` — `status` is the target enum name.
   * The actor comes from the token and is never sent. `reason` is RECORDED ONLY
   * for `Cancelled`; sending it with any other target is accepted and ignored.
   * Returns the full task.
   */
  changeStatus: (id: string) => `/api/tasks/${id}/status`,
  /**
   * Block toggle, orthogonal to status. PUT `{ isBlocked, reason? }` — `reason`
   * is read only when blocking. IDEMPOTENT in both directions: repeating a block
   * or an unblock succeeds, changes nothing, and raises no event. Legal only
   * while the task is live (Pending | InProgress). Returns the full task.
   */
  block: (id: string) => `/api/tasks/${id}/block`,
} as const

/**
 * Task PAGES (client routes), as opposed to the API routes above. One task opens
 * on the tasks screen, selected — `/tasks/{id}` only redirects here.
 */
export const TASK_PAGES = {
  list: '/tasks',
  selected: (id: string) => `/tasks?task=${encodeURIComponent(id)}`,
} as const
