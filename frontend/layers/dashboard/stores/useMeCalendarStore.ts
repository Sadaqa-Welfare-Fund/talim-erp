import { SRM_ROUTES } from '~~/layers/shared/constants/srm-routes'
import type { MeCalendar, MeCalendarItem } from '~~/layers/shared/types/me-calendar'
import { monthBounds } from '~~/layers/dashboard/utils/month-bounds'

function firstOfMonth(d: Date): Date {
  return new Date(d.getFullYear(), d.getMonth(), 1)
}

/**
 * The dashboard calendar: ONE local month of the caller's own items, paged
 * with prev/next/today. Kept apart from `useMeOverviewStore` on purpose — a
 * month change must never touch the KPI tiles or the due-soon lists.
 *
 * `forbidden: 'soft'` so a 403 does not redirect the home page to `/no-access`;
 * `toast: false` so it does not double the overview's soft-403 toast (both
 * endpoints share the `srm.access` gate). A 4xx/5xx still toasts once.
 */
export const useMeCalendarStore = defineStore('srmMeCalendar', () => {
  /** Local midnight of the shown month's 1st. */
  const month = ref<Date>(firstOfMonth(new Date()))
  const items = ref<MeCalendarItem[]>([])
  const loading = ref(false)
  const error = ref<string | null>(null)

  /**
   * Only the newest request may write. A month key is not enough: `today()`
   * and the reload after creating a task re-request the SAME month, and a late
   * older reply would wipe the task just created.
   */
  let requestToken = 0

  async function load(target: Date) {
    const next = firstOfMonth(target)
    // The old month's items are wrong for the new grid — clear them now, not
    // when the reply lands.
    if (next.getTime() !== month.value.getTime()) items.value = []
    month.value = next

    const token = ++requestToken
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const { from, to } = monthBounds(next.getFullYear(), next.getMonth())
      const res = await api.get<MeCalendar>(SRM_ROUTES.meCalendar, { from, to }, { forbidden: 'soft', toast: false })
      if (token !== requestToken) return
      items.value = res.items
    }
    catch (e) {
      if (token !== requestToken) return
      items.value = []
      error.value = e instanceof Error ? e.message : 'Failed to load your calendar'
    }
    finally {
      if (token === requestToken) loading.value = false
    }
  }

  const prev = () => load(new Date(month.value.getFullYear(), month.value.getMonth() - 1, 1))
  const next = () => load(new Date(month.value.getFullYear(), month.value.getMonth() + 1, 1))
  const today = () => load(new Date())
  const reload = () => load(month.value)

  return { month, items, loading, error, load, prev, next, today, reload }
})
