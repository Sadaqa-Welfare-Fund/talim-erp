/**
 * Notification API routes.
 *
 * NO ROUTE TAKES A USER ID, and none may be added. Every endpoint acts on the
 * caller resolved from the Bearer token at the gateway; there is no parameter
 * for anybody else's inbox. A previous implementation of this feature reached
 * for `/notifications/user/{userId}` — the shape that lets a client ask for a
 * stranger's mail — and it was removed from the API for that reason.
 */
export const NOTIFICATION_ROUTES = {
  /**
   * The inbox. Takes `pageNumber`, `pageSize` and an optional `unreadOnly`.
   * Newest first, stable ordering.
   */
  list: '/api/notifications',
  /**
   * Marks ONE notification read. **`POST`, not `PUT`** — the previous
   * implementation sent `PUT` against this same endpoint and every call failed.
   *
   * No body: the owner comes from the token. Idempotent, so a second call is
   * `204` as well.
   *
   * TWO FAILURE CODES, NOT ONE. `404` is an id that names nothing, or a caller
   * with no mirrored local user. `403` is a notification that exists and
   * belongs to somebody else. This comment used to claim the API refused to
   * distinguish them, and that claim is why the store branched on 404 alone —
   * so a 403 fell through to the default policy and redirected the reader out
   * of their own inbox. It was written from a guide rather than from the
   * contract.
   */
  markRead: (id: string) => `/api/notifications/${id}/read`,
  /** Marks every notification read. `POST`, no body, always `204`. */
  markAllRead: '/api/notifications/read-all',
  /**
   * `GET` lists every channel; `PUT` writes ONE, as `{ channel, isEnabled }`.
   * The `PUT` is the only route in this module behind a permission other than
   * `notifications.access`.
   */
  preferences: '/api/notifications/preferences',
} as const
