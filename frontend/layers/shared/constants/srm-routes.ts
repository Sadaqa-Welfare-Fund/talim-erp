/**
 * Cross-module SRM routes — the ones that belong to no single module layer.
 * `useApi()` prefixes `/api/proxy`, so `overview` resolves to
 * `${gateway}/api/srm/overview`.
 */
export const SRM_ROUTES = {
  /**
   * The composite overview: one request carrying each module's own statistics
   * body as an optional member.
   *
   * Takes ONE parameter, `modules` — and it is not a data filter. It chooses
   * WHICH MEMBERS EXIST and changes no number inside any of them. It is also the
   * only cost control a caller has: the endpoint fans out to roughly 43
   * sequential queries for all seven modules and fetches nothing it was not
   * asked for.
   *
   * ⚠ Naming a module the caller cannot read fails the ENTIRE request with 403,
   * where omitting the parameter would have dropped that member silently. So a
   * caller must send the intersection of what it renders and what it may read,
   * and never a fixed list.
   *
   * Gate permission is `srm.access`; each member additionally requires that
   * module's read. An unknown module name is 400 and consults nothing.
   *
   * No current frontend caller — the home page that drove this (module
   * KPI/funnel/ring portfolio) was retired in favour of the caller-scoped
   * `meOverview` below. Left in place: the backend endpoint still exists, and
   * a future cross-module report is the shape this was built for.
   */
  overview: '/api/srm/overview',

  /**
   * The personal dashboard overview for the current caller: their own tasks,
   * projects, and campaigns due soon. Takes no parameters. Gated with
   * `forbidden: 'soft'` — see `useMeOverviewStore` — so a caller lacking
   * `srm.access` gets an empty dashboard instead of a redirect.
   */
  meOverview: '/api/srm/me/overview',

  /**
   * The caller's own calendar items for `[from, to)` — Z-form instants, at most
   * 62 days apart (see `monthBounds`). Gate is `srm.access`; each module is
   * included only with its read permission, silently omitted otherwise.
   */
  meCalendar: '/api/srm/me/calendar',
} as const
