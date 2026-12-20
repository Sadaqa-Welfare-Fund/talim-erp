import { PARTNER_ROUTES } from '../constants/partner-routes'
import type { PartnerActivityEntry, PartnerActivityPage } from '../types/partner'

/**
 * Fixed, and deliberately not user-configurable — the same five every partner
 * detail panel uses, via `AppPaginator`. The panel's height needs a ceiling no
 * matter how long the partner's history grows, and the size of that ceiling is
 * not a decision the reader gains anything by making.
 */
const PAGE_SIZE = 5

/**
 * Owns a partner's audit trail — a paged collection, so it lives apart from
 * `usePartnerStore`, which owns the entity's own fields.
 *
 * Pages REPLACE. This was built the other way first, accumulating behind a
 * "load older entries" button so the timeline read as one continuous history.
 * That reasoning assumed a reader working through the whole trail in sequence,
 * and missed that accumulation is unbounded by construction — the panel grew
 * without a ceiling inside a tab that shares the page with everything else.
 *
 * Now shaped like `useContactsStore` and `useProjectsStore`: the query is owned
 * here (including the partner id, so the paginator can drive a page change
 * without re-supplying it), loads replace, and the paginator's zero-based page
 * is translated to the API's one-based page in one place.
 */
export const usePartnerActivityStore = defineStore('partnerActivity', () => {
  const items = ref<PartnerActivityEntry[]>([])
  const loading = ref(false)
  const partnerId = ref<string | null>(null)
  const pageNumber = ref(1)
  const totalCount = ref(0)
  const totalPages = ref(0)

  /**
   * Guards against out-of-order responses. Only the newest request may write —
   * and that matters more here than "stale rows": the response also sets
   * `pageNumber`, so a late reply would drag the paginator back to a page the
   * user already left. Two clicks on the paginator are enough to reach it.
   */
  let requestToken = 0

  async function load() {
    if (!partnerId.value) return
    const token = ++requestToken
    loading.value = true
    try {
      const api = useApi()
      const res = await api.get<PartnerActivityPage>(PARTNER_ROUTES.activity(partnerId.value), {
        pageNumber: pageNumber.value,
        pageSize: PAGE_SIZE,
      })
      if (token !== requestToken) return
      items.value = res.items
      pageNumber.value = res.page
      totalCount.value = res.totalCount
      totalPages.value = res.totalPages
    }
    catch {
      // useApi already surfaced the error; keep whatever we already hold so a
      // failed page change doesn't wipe the entries the user is reading.
    }
    finally {
      // A superseded request must not clear the flag the newest one still owns.
      if (token === requestToken) loading.value = false
    }
  }

  /**
   * Loads the newest page for a partner, replacing anything held. The panel
   * remounts on every tab open (the strip is lazy), so this both refreshes the
   * trail and prevents a previous visit's entries from lingering.
   */
  function loadFor(id: string) {
    partnerId.value = id
    pageNumber.value = 1
    items.value = []
    return load()
  }

  /** Moves to another page of the trail. */
  function setPage({ page }: { page: number }) {
    // The paginator is zero-based; the API is one-based. Page size is fixed, so
    // the event's `rows` is not read — there is no way to change it.
    pageNumber.value = page + 1
    return load()
  }

  return { items, loading, pageNumber, totalCount, totalPages, pageSize: PAGE_SIZE, loadFor, setPage }
})
