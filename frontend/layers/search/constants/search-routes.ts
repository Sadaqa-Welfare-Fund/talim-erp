/**
 * Global search API routes. `useApi()` prefixes `/api/proxy`, so `quick` resolves to
 * `${gateway}/api/srm/search/quick`.
 */
export const SEARCH_ROUTES = {
  /**
   * `GET ?q=&perType=` — the palette: top hits per type (`perType` 1..10, default 5) plus a count per type.
   * `q` is required, at most 200 characters, at most 8 tokens, and needs a token with two or more
   * letters/digits in a row; otherwise 400.
   */
  quick: '/api/srm/search/quick',
  /**
   * `POST` — one paged list across the selected types, with facets and an optional filter tree. A read despite
   * the verb. Unset members must be omitted: an unknown member is a 400.
   */
  search: '/api/srm/search',
  /** `GET` — the filter field registry and statuses per type. Static, identical for every caller. */
  fields: '/api/srm/search/fields',
} as const
