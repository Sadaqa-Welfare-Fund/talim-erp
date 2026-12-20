/**
 * Contact API routes. `useApi()` prefixes `/api/proxy`, so `list` resolves to
 * `${gateway}/api/contacts`.
 */
export const CONTACT_ROUTES = {
  /**
   * Paged contacts list. Takes `partnerId`, `isActive`, `pageNumber`, and
   * `pageSize` — all optional filters except the paging pair.
   */
  list: '/api/contacts',
  /**
   * Counts for the stats strip. Takes NO query parameters — it always describes
   * every contact, active or not. The list's filters are silently IGNORED here
   * (unknown keys are not validated), which is exactly why none should be sent:
   * parameters on the wire would tell a reader the figures are filtered. Same
   * permission as the list, `srm:contacts.read`.
   */
  statistics: '/api/contacts/statistics',
  /** Create a contact. `POST` — same path as `list`, different verb. */
  create: '/api/contacts',
  /** A single contact's full profile. */
  get: (id: string) => `/api/contacts/${id}`,
  /**
   * Update a contact. `PUT` — FULL REPLACE: an omitted field is cleared, not
   * left alone. Does not accept `isActive` (status is its own endpoint).
   */
  update: (id: string) => `/api/contacts/${id}`,
  /** Replace the contact's tag set and nothing else. `PUT { tagIds }` → the full contact. */
  tags: (id: string) => `/api/contacts/${id}/tags`,
  /** Paged audit trail for a contact, newest first. Takes `pageNumber`/`pageSize`. */
  activity: (id: string) => `/api/contacts/${id}/activity`,
  /** Two-state active flag. `POST` `{ isActive }`; returns the full contact. */
  setActive: (id: string) => `/api/contacts/${id}/active`,
} as const
