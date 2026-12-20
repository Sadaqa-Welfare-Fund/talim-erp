/**
 * Campaign API routes. `useApi()` prefixes `/api/proxy`, so `list` resolves to
 * `${gateway}/api/campaigns`.
 */
export const CAMPAIGN_ROUTES = {
  /**
   * Paged campaigns list. Takes `search`, `status`, `campaignTypeIds[]`,
   * `from`/`to`, `includeArchived`, and the paging pair — all optional.
   */
  list: '/api/campaigns',
  /**
   * Status breakdown for the stats strip. Takes NO query parameters — it always
   * counts every campaign, archived included, soft-deleted excluded. Passing the
   * list's filters is silently ignored (unknown keys are no longer validated, so
   * even `from=garbage` returns 200), which is exactly why nothing should be
   * passed: parameters on the wire would tell a reader the tiles are filtered.
   * Same permission as the list, `srm:campaigns.read`.
   */
  statistics: '/api/campaigns/statistics',
  /** Create a campaign. `POST` → the full campaign. */
  create: '/api/campaigns',
  /** A single campaign's full profile. */
  get: (id: string) => `/api/campaigns/${id}`,
  /**
   * Lifecycle transition. `PUT` `{ status: <target> }` — send the DESTINATION
   * state; the server resolves Activate/Reopen/Restore.
   *
   * An illegal transition currently answers **500**, not 400, carrying the rule
   * text in `detail`. Treat the status code as unstable and the detail as the
   * signal — a branch written against 400 here would be dead code.
   */
  changeStatus: (id: string) => `/api/campaigns/${id}/status`,
  /** Profile update — `PUT`, FULL REPLACE. Does not accept `status`. */
  update: (id: string) => `/api/campaigns/${id}`,
  /** Replace the campaign's tag set and nothing else. `PUT { tagIds }` → the full campaign. */
  tags: (id: string) => `/api/campaigns/${id}/tags`,
  /** Paged audit trail, newest first. Takes `pageNumber`/`pageSize`. */
  activity: (id: string) => `/api/campaigns/${id}/activity`,
} as const
