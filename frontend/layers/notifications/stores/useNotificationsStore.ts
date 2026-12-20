import { NOTIFICATION_ROUTES } from '../constants/notification-routes'
import type {
  NotificationInbox,
  NotificationItem,
  NotificationPreference,
  NotificationChannel,
} from '../types/notification'

/** The full inbox page. The dropdown asks for far fewer. */
export const INBOX_PAGE_SIZE = 20
/** The bell's peek. Small on purpose — see `NotificationDropdown`. */
export const DROPDOWN_PAGE_SIZE = 5

/**
 * How often the inbox is re-read while the bell is mounted and the tab is
 * visible. Chosen, not defaulted: a task assignment is not a chat message, and
 * a minute of latency on a bell costs less than a request every few seconds
 * from every open tab of every logged-in user.
 *
 * This is the whole synchronisation mechanism today. When realtime lands, it
 * replaces the CALLER of `fetchInbox` and nothing else in this store.
 */
export const POLL_INTERVAL_MS = 60_000

/**
 * The caller's notifications: the inbox, the unread count behind the bell, and
 * the channel preferences.
 *
 * NO USER ID ANYWHERE. Every endpoint acts on the caller resolved from the
 * token at the gateway. This store never learns whose inbox it holds, and there
 * is no parameter it could pass to ask for anyone else's.
 *
 * `unreadCount` IS THE SERVER'S NUMBER. It is assigned from the response on
 * every read and never derived from a list. The two answer different questions:
 * a list is one page of one query, the count is global. A client that counts
 * under-reports precisely when there is most to report, and gets *smaller* as
 * the user pages forward.
 *
 * Local adjustment between reads is deliberate and provisional — a click has to
 * land immediately — and every read overwrites it. There is no reconciliation
 * step, because a page cannot be reconciled against a total.
 *
 * TWO LISTS, ONE COUNT, AND THAT SPLIT IS THE POINT. The bell and the inbox page
 * ask DIFFERENT QUESTIONS of the same endpoint — the bell's latest five versus
 * the inbox's twenty — so they cannot share an array. They did at first, and
 * the result was that a user reading the inbox watched their twenty rows become
 * five the moment the poll fired sixty seconds later, with the paginator
 * recalculated against a different query. `unreadCount` is shared because it is
 * genuinely one number: global, query-independent, the same in both responses.
 */
export const useNotificationsStore = defineStore('notifications', () => {
  /** The inbox page's list: read and unread alike, its own paging. */
  const items = ref<NotificationItem[]>([])
  /** The bell's list: latest five, read and unread alike, never paged. */
  const dropdownItems = ref<NotificationItem[]>([])
  const unreadCount = ref(0)
  const pageNumber = ref(1)
  const totalCount = ref(0)
  const totalPages = ref(0)
  /**
   * The total number of notifications the caller has EVER received, from the
   * dropdown's own read of `res.page.totalCount`. Not the inbox's `totalCount`
   * above — that one only exists once the inbox page has been opened, and the
   * bell must know whether to show its empty state before that ever happens.
   * Zero means "never sent one", which is the only case the empty state may
   * answer to; a caller with five read notifications and none unread is not
   * "caught up", they simply have nothing new, and the rows still belong on
   * screen.
   */
  const dropdownTotal = ref(0)
  const loading = ref(false)
  /**
   * The bell's own flag. Separate from `loading` for the same reason the lists
   * are separate: the inbox's spinner must not answer to a poll firing
   * underneath it, and the dropdown must not claim "all caught up" while its
   * first read is still in flight.
   */
  const unreadLoading = ref(false)
  const error = ref<string | null>(null)

  const preferences = ref<NotificationPreference[]>([])
  const preferencesLoading = ref(false)

  /**
   * Guards against out-of-order responses — one token per list, because the two
   * queries are independent and a slow inbox read must not be cancelled by a
   * fast dropdown one. Same idiom the activity stores use.
   */
  let inboxToken = 0
  let unreadToken = 0

  /**
   * Reads a page of the FULL inbox — read and unread — and re-anchors the
   * unread count on the server's figure.
   *
   * Owns `items` and the paging refs. Nothing else writes them, which is what
   * keeps a poll from moving a user who is on page three.
   */
  async function fetchInbox(page = 1) {
    const token = ++inboxToken
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const res = await api.get<NotificationInbox>(NOTIFICATION_ROUTES.list, {
        pageNumber: page,
        pageSize: INBOX_PAGE_SIZE,
        unreadOnly: false,
      })
      if (token !== inboxToken) return

      // Note the nesting: the page fields live under `res.page`, not on `res`.
      // Every other paged read in this app is flat. See `NotificationInbox`.
      items.value = res.page.items
      pageNumber.value = res.page.page
      totalCount.value = res.page.totalCount
      totalPages.value = res.page.totalPages
      // The count comes from the response. Never a filter over a list.
      unreadCount.value = res.unreadCount
    }
    catch (e) {
      if (token !== inboxToken) return
      error.value = e instanceof Error ? e.message : 'Failed to load notifications'
    }
    finally {
      // A superseded request must not clear the flag the newest one still owns.
      if (token === inboxToken) loading.value = false
    }
  }

  /**
   * Reads the bell's slice — the latest five, read and unread alike — and
   * re-anchors the count and the ever-received total. This is what the poll
   * calls.
   *
   * Writes `dropdownItems`, `unreadCount` and `dropdownTotal` and NOTHING ELSE.
   * It must not touch the inbox paging refs: the badge is global, the page
   * belongs to whoever is reading it, and conflating the two is the defect this
   * split exists to remove.
   */
  async function fetchDropdown() {
    const token = ++unreadToken
    unreadLoading.value = true
    try {
      const api = useApi()
      const res = await api.get<NotificationInbox>(NOTIFICATION_ROUTES.list, {
        pageNumber: 1,
        pageSize: DROPDOWN_PAGE_SIZE,
        unreadOnly: false,
      })
      if (token !== unreadToken) return

      dropdownItems.value = res.page.items
      unreadCount.value = res.unreadCount
      // Ever-received, not "on this page". This is what tells the empty state
      // apart from a caller who simply has nothing unread right now.
      dropdownTotal.value = res.page.totalCount
    }
    catch {
      // The bell fails quietly. It polls, so the next attempt is a minute away,
      // and an error banner on a topbar icon reports a problem the user has no
      // action for.
    }
    finally {
      if (token === unreadToken) unreadLoading.value = false
    }
  }

  function statusOf(e: unknown): number | undefined {
    const err = e as { statusCode?: number, response?: { status?: number } }
    return err?.statusCode ?? err?.response?.status
  }

  /**
   * The two codes mark-read answers with, and BOTH mean the same thing to this
   * client: the list is describing something the server will not act on.
   *
   * `404` is an id naming nothing. `403` is a notification that exists and is
   * somebody else's. The API distinguishes them deliberately, so as not to
   * confirm a stranger's mail exists — but from here the response is identical:
   * refetch, do not report.
   *
   * The 403 arm matters more than it looks. Left unhandled it does not fail
   * quietly: `useApi`'s default policy treats a 403 as a lost grant and
   * navigates to `/no-access`, so a click on one stale row throws the reader
   * out of their own inbox.
   */
  function isStaleRow(e: unknown): boolean {
    const status = statusOf(e)
    return status === 404 || status === 403
  }

  /**
   * Marks one notification read — OPTIMISTICALLY, WITH ROLLBACK.
   *
   * The snapshot is taken before the mutation, not after, because optimism
   * without rollback is worse than waiting: the row claims to be read, the
   * request fails, and nothing ever corrects it. Both halves or neither.
   *
   * The optimism itself is not a flourish. This fires on a click on a list row,
   * and a click with a network round trip before any visible response reads as
   * a click that did not register. The endpoint answers `204` and is
   * idempotent, so success is the overwhelmingly common case.
   *
   * ALREADY READ IS A NO-OP. Without this guard, clicking a read row decrements
   * the count a second time — the defect the previous implementation shipped.
   *
   * A `404` OR A `403` IS NOT AN ERROR TO REPORT. The first is an id naming
   * nothing, the second is somebody else's notification; the API tells them
   * apart so as not to confirm a stranger's mail exists. Either way this client
   * is holding a row the server will not act on, which means the list is stale:
   * refetch, do not toast — and in the 403 case, do not let the default policy
   * evict the reader from the page.
   */
  /**
   * Every copy of one notification, across both lists.
   *
   * The same row can be loaded twice — once in the inbox page and once in the
   * bell — and marking it read has to move both, or the dropdown keeps offering
   * something the page already shows as read.
   */
  function copiesOf(id: string): NotificationItem[] {
    return [
      items.value.find((n) => n.id === id),
      dropdownItems.value.find((n) => n.id === id),
    ].filter((n): n is NotificationItem => !!n)
  }

  async function markRead(id: string): Promise<boolean> {
    const copies = copiesOf(id)
    if (copies.some((n) => n.readAt)) return true

    const previous = copies.map((n) => n.readAt)
    const previousCount = unreadCount.value

    const now = new Date().toISOString()
    for (const n of copies) n.readAt = now
    // The dropdown shows read and unread alike, so a row just read STAYS —
    // restyled by the template's read/unread treatment, not removed. Nothing
    // here touches `dropdownItems`'s membership or order.
    unreadCount.value = Math.max(0, unreadCount.value - 1)

    try {
      const api = useApi()
      // `soft`, so a 403 toasts and rethrows into the catch below instead of
      // navigating to `/no-access`. A stale row is not a lost grant.
      await api.post<unknown>(NOTIFICATION_ROUTES.markRead(id), undefined, { forbidden: 'soft' })
      return true
    }
    catch (e) {
      copies.forEach((n, i) => { n.readAt = previous[i] ?? null })
      unreadCount.value = previousCount
      // Still re-read, because the snapshot is only the state this client had:
      // it restores what the click undid, and the server settles the rest. Now
      // it is a correction rather than the recovery itself, so it is free to
      // fail.
      await fetchDropdown()
      // Only if the inbox is holding rows, the same guard `markAllRead` uses
      // and for the same reason: this can be reached from the bell, on a page
      // that never opened the inbox, and an empty list has no stale row to
      // correct. Unguarded it spent a twenty-row read on nobody, and a failed
      // one left `error` set in a store no page on screen is reading.
      if (isStaleRow(e) && items.value.length) await fetchInbox(pageNumber.value)
      return false
    }
  }

  /**
   * Marks everything read. Optimistic like `markRead`, then refetches so the
   * list and the count both come from the server rather than from what this
   * client happened to be holding — the endpoint clears rows this page never
   * loaded.
   *
   * `204` unconditionally, so there is no per-item outcome to report.
   */
  async function markAllRead(): Promise<boolean> {
    const previousItems = items.value.map((n) => ({ ...n }))
    const previousDropdown = dropdownItems.value.map((n) => ({ ...n }))
    const previousCount = unreadCount.value

    const now = new Date().toISOString()
    for (const n of items.value) n.readAt ??= now
    // Marked in place, not emptied: the dropdown shows read and unread alike,
    // so the rows stay on screen, restyled by the template as read.
    for (const n of dropdownItems.value) n.readAt ??= now
    unreadCount.value = 0

    try {
      const api = useApi()
      await api.post<unknown>(NOTIFICATION_ROUTES.markAllRead)
      // Both lists come back from the server: the endpoint clears rows this
      // client never loaded, so neither list can be brought up to date from
      // what it happened to be holding. The inbox is only re-read if it was
      // loaded at all — this can be triggered from the dropdown, on a page that
      // never opened the inbox.
      await Promise.all([
        fetchDropdown(),
        previousItems.length ? fetchInbox(pageNumber.value) : Promise.resolve(),
      ])
      return true
    }
    catch {
      items.value = previousItems
      dropdownItems.value = previousDropdown
      unreadCount.value = previousCount
      return false
    }
  }

  /**
   * Reads every channel's setting. The endpoint always reports all of them, so
   * this replaces the list wholesale rather than merging onto local defaults —
   * a channel the backend stops reporting stops being offered, with no release.
   */
  async function fetchPreferences() {
    preferencesLoading.value = true
    try {
      const api = useApi()
      preferences.value = await api.get<NotificationPreference[]>(NOTIFICATION_ROUTES.preferences)
    }
    catch (e) {
      error.value = e instanceof Error ? e.message : 'Failed to load preferences'
    }
    finally {
      preferencesLoading.value = false
    }
  }

  /**
   * Writes ONE channel. Optimistic with rollback, for the same reason as
   * `markRead`: a toggle that waits for the network reads as a toggle that
   * ignored the click.
   *
   * `soft`, because reading these settings and changing them are DIFFERENT
   * GRANTS. The page admits `notifications.access` and disables the toggles
   * without `notifications:preferences.manage`, so the only way this write sees
   * a 403 is the manage grant being revoked while the page is open, with the
   * client still holding the older answer. That caller belongs on the page they
   * are standing on: the toggle goes back and a toast says why.
   */
  async function setPreference(channel: NotificationChannel, isEnabled: boolean): Promise<boolean> {
    const pref = preferences.value.find((p) => p.channel === channel)
    const previous = pref?.isEnabled
    if (pref) pref.isEnabled = isEnabled

    try {
      const api = useApi()
      await api.put<unknown>(
        NOTIFICATION_ROUTES.preferences,
        { channel, isEnabled },
        { forbidden: 'soft' },
      )
      return true
    }
    catch {
      if (pref && previous !== undefined) pref.isEnabled = previous
      return false
    }
  }

  return {
    items,
    dropdownItems,
    unreadCount,
    pageNumber,
    totalCount,
    totalPages,
    dropdownTotal,
    loading,
    unreadLoading,
    error,
    preferences,
    preferencesLoading,
    fetchInbox,
    fetchDropdown,
    markRead,
    markAllRead,
    fetchPreferences,
    setPreference,
  }
})
