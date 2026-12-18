import { useNotificationsStore, POLL_INTERVAL_MS } from '../stores/useNotificationsStore'

/**
 * Keeps the unread count fresh while the bell is on screen.
 *
 * THIS IS THE SEAM. Polling is the whole synchronisation mechanism today, and
 * it is isolated here rather than spread through the bell so that realtime,
 * when it lands, replaces this file and nothing else. Every action in the store
 * is identical under either — only who calls `fetchInbox` differs.
 *
 * PAUSED WHILE THE TAB IS HIDDEN, and resumed with an immediate read rather
 * than after another full interval. A background tab notifying nobody should
 * not be asking, and a tab just brought forward is exactly when the answer
 * matters most.
 *
 * Reads the BELL's own slice through `fetchDropdown`, which writes the dropdown
 * list, the count and the ever-received total, and touches nothing else. The
 * inbox page owns `items` and the paging refs, so a poll cannot move a user who
 * is on page three — a promise this comment made while the two shared one
 * array, and which the code now actually keeps.
 */
/**
 * @param enabled Whether this caller may read notifications at all. Taken as a
 * getter and honoured on EVERY read, not just at mount.
 *
 * The gate belongs here rather than at the call site, and a test caught why: a
 * `v-if` in the bell's template gates the MARKUP, while `<script setup>` runs
 * regardless — so the component rendered nothing and polled the inbox every
 * minute for a caller with no permission to see it. Every one of those requests
 * would have answered 403.
 */
export function useNotificationsPoll(enabled: () => boolean) {
  const store = useNotificationsStore()
  let timer: ReturnType<typeof setInterval> | null = null

  function read() {
    if (!enabled()) return Promise.resolve()
    return store.fetchDropdown()
  }

  function start() {
    if (timer || !enabled()) return
    timer = setInterval(() => void read(), POLL_INTERVAL_MS)
  }

  function stop() {
    if (!timer) return
    clearInterval(timer)
    timer = null
  }

  function onVisibilityChange() {
    if (document.hidden) {
      stop()
      return
    }
    void read()
    start()
  }

  onMounted(() => {
    if (!enabled()) return
    void read()
    start()
    document.addEventListener('visibilitychange', onVisibilityChange)
  })

  onUnmounted(() => {
    stop()
    document.removeEventListener('visibilitychange', onVisibilityChange)
  })

  return { read }
}
