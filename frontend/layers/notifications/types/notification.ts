/**
 * Notification domain types, matching the live API wire.
 *
 * SIX FIELDS ON A ROW, AND NO SEVENTH. There is no `type`, `severity`, `level`
 * or `channel` on an inbox row, and none may be added speculatively. A previous
 * implementation of this same feature declared
 * `'Info' | 'Success' | 'Warning' | 'Error'` and rendered a severity tag from
 * it; the API has never returned that field, so the value was `undefined` on
 * every notification ever displayed and the tag rendered its fallback branch
 * forever. A field the wire does not carry is not a default — it is a lie the
 * type tells every reader who trusts it.
 *
 * The inbox returns InApp rows ONLY. Email delivery exists and is filtered out
 * server-side, so a channel discriminator here would have exactly one value.
 */

/**
 * One notification, as returned inside the inbox envelope.
 *
 * `readAt` IS THE READ STATE — a nullable timestamp, not a boolean. `null`
 * means unread. Modelling it as `isRead` would discard when it was read, which
 * the API took the trouble to send.
 */
export interface NotificationItem {
  id: string
  subject: string
  /**
   * PLAIN TEXT, and rendered as text. The stored body carries no markup, so
   * there is nothing to gain by interpolating it as HTML — and the realtime
   * payload for the same notification may carry email layout markup, so there
   * is something to lose the day the two are unified.
   */
  body: string
  createdOnUtc: string
  /** `null` while unread; the moment it was read otherwise. */
  readAt: string | null
  /**
   * A path INSIDE this application — `/tasks/{id}` — or null. Navigated with
   * the router, never treated as an external link. A notification without one
   * is still readable and still markable; it simply leads nowhere.
   */
  actionUrl: string | null
}

/**
 * `GET /api/notifications` — the inbox.
 *
 * ⚠ THIS ENVELOPE IS SHAPED UNLIKE EVERY OTHER PAGED READ IN THIS APPLICATION.
 * The others return `{ items, page, pageSize, totalCount, totalPages }` at the
 * top level. This one nests those five under `page` and carries `unreadCount`
 * as their sibling.
 *
 * Modelled as it arrives, deliberately. Flattening it here to match the house
 * shape would hide the difference inside a mapping function, where the next
 * reader meets it as a surprise instead of as a type — and this codebase
 * already carries one envelope asymmetry (`pageNumber` on the request, `page`
 * on the response) that cost a debugging session to notice.
 *
 * `unreadCount` IS GLOBAL AND `items` IS ONE PAGE. They are not two views of
 * the same number and must never be reconciled: the count is the badge, always.
 */
export interface NotificationInbox {
  page: {
    items: NotificationItem[]
    page: number
    pageSize: number
    totalCount: number
    totalPages: number
  }
  unreadCount: number
}

/**
 * A delivery channel the caller may opt out of.
 *
 * `Sms` is declared by the backend and NOT DELIVERED ON. It is kept in the
 * union because the endpoint reports it — dropping it would make the response
 * unassignable — and the UI renders its control disabled rather than hiding it.
 */
export type NotificationChannel = 'Email' | 'Sms' | 'InApp'

/**
 * One channel's setting, from `GET /api/notifications/preferences`.
 *
 * OPT-OUT: the absence of a stored record means enabled, and the endpoint
 * always reports every channel. So there is no "unset" state to render, and the
 * response is authoritative rather than a partial overlay on a default.
 */
export interface NotificationPreference {
  channel: NotificationChannel
  isEnabled: boolean
}

