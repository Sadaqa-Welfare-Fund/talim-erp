/**
 * Project API routes. `useApi()` prefixes `/api/proxy`, so `list` resolves to
 * `${gateway}/api/projects`.
 */
export const PROJECT_ROUTES = {
  /**
   * Paged projects list, ordered by `code` ascending (no sort parameter).
   *
   * Filters, all optional:
   *   partnerIds / campaignIds / countryIds / projectTypeIds
   *       Guid arrays in REPEAT-KEY form — `?partnerIds=a&partnerIds=b`.
   *       Comma-separated values bind too; ofetch emits the repeated form
   *       already, so arrays are passed through as-is.
   *   status / priority
   *       The enum NAME, case-insensitive. `InProgress` binds;
   *       `"In Progress"` returns 400. Invalid values are a validation error,
   *       not an ignored filter — so omit rather than send empty.
   *   search
   *       Substring over code or title.
   *   from / to
   *       ISO 8601, period OVERLAP rather than a creation range.
   *
   * Paging is validated like every other list: `pageSize` is bounded 1..100 and
   * an offset that would overflow a 32-bit int is a 400 rather than a failure at
   * query time. The fixed page sizes this app issues remain fixed for their own
   * reasons, not because the endpoint is defenceless.
   */
  list: '/api/projects',
  /**
   * Portfolio figures for the stats strip. Takes NO query parameters — it always
   * describes every project, whatever its status. The list's filters are
   * silently IGNORED here (unknown keys are not validated), which is exactly why
   * none should be sent: parameters on the wire would tell a reader the figures
   * are filtered. Same permission as the list, `srm:projects.read`.
   */
  statistics: '/api/projects/statistics',
  /** Create a project. `POST` the flat write shape → the full project. */
  create: '/api/projects',
  /** A single project's full profile. */
  get: (id: string) => `/api/projects/${id}`,
  /** Full-replace the editable detail slice. `PUT` → the full project. */
  update: (id: string) => `/api/projects/${id}`,
  /** Replace the project's tag set and nothing else. `PUT { tagIds }` → the full project. */
  tags: (id: string) => `/api/projects/${id}/tags`,
  /** Paged audit trail for a project, newest first. Takes `pageNumber`/`pageSize`. */
  activity: (id: string) => `/api/projects/${id}/activity`,
  /**
   * The project's status transitions, oldest first, with the full rejection and
   * cancellation reasons — the detail page's lifecycle stepper. Unpaged.
   */
  lifecycle: (id: string) => `/api/projects/${id}/lifecycle`,
  /**
   * Progress-axis transition. PUT `{ status, reason? }` — `status` is the target
   * enum name; `reason` is required only for `Rejected`. Returns the full project.
   */
  changeStatus: (id: string) => `/api/projects/${id}/status`,
  /**
   * Health-axis toggle, orthogonal to status. POST `{ isPaused, reason? }` —
   * `reason` is read only when pausing. Returns the full project.
   */
  pause: (id: string) => `/api/projects/${id}/pause`,
} as const
