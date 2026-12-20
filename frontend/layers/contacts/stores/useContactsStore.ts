import { CONTACT_ROUTES } from '../constants/contact-routes'
import type { Contact, ContactPage, ContactsListParams } from '../types/contact'

/**
 * Fixed, not a default — there is no control to change it. Every partner detail
 * panel shows five at a time via `AppPaginator`, so the panels stay the same
 * height as each other and none of them can grow without bound.
 */
const PAGE_SIZE = 5

/**
 * Owns the contacts list and — deliberately — the whole query behind it.
 *
 * The filter and the page number are COUPLED: page 3 of "active only" addresses
 * different rows than page 3 of "everything". Holding them in one object with
 * one owner is what stops the silent failure where a user toggles the filter on
 * page 3, the request returns nothing, and the paginator reports pages that do
 * not exist. `setActiveFilter` resetting the page is that coupling made
 * structural rather than something every caller must remember — which is also
 * why it is not a `watch` (a watcher resets one tick later, and the paginator
 * can emit against the stale page in between).
 *
 * Serves both listings: with `partnerId` for a partner's roster, without it for
 * the standalone `/contacts` page. Same query, one field different.
 */
export const useContactsStore = defineStore('contacts', () => {
  const items = ref<Contact[]>([])
  const loading = ref(false)
  const totalCount = ref(0)
  const totalPages = ref(0)

  /**
   * Single source of truth for the request. `isActive: undefined` means "no
   * restriction" — the param is omitted rather than sent empty. The endpoint
   * also accepts `isActive=false` (inactive only), which the UI never sets:
   * "show me only the retired people" is not a question anyone asks of a roster.
   */
  const query = ref<ContactsListParams>({
    partnerId: undefined,
    isActive: true,
    pageNumber: 1,
    pageSize: PAGE_SIZE,
  })

  const includesInactive = computed(() => query.value.isActive === undefined)

  /**
   * Guards against out-of-order responses. Only the newest request may write —
   * and that matters more here than "stale rows": the response also sets
   * `pageNumber`, so a late reply would drag the paginator back to a page the
   * user already left. Two clicks on the paginator are enough to reach it.
   */
  let requestToken = 0

  async function load() {
    const token = ++requestToken
    loading.value = true
    try {
      const api = useApi()
      const { partnerId, isActive, pageNumber, pageSize } = query.value
      const page = await api.get<ContactPage>(CONTACT_ROUTES.list, {
        // Spread-if rather than passing undefined: the param is absent from the
        // query string, not present and empty.
        ...(partnerId ? { partnerId } : {}),
        ...(isActive === undefined ? {} : { isActive }),
        pageNumber,
        pageSize,
      })
      if (token !== requestToken) return
      items.value = page.items
      query.value.pageNumber = page.page
      query.value.pageSize = page.pageSize
      totalCount.value = page.totalCount
      totalPages.value = page.totalPages
    }
    catch {
      // useApi already surfaced the error; keep whatever we already hold so a
      // failed page change doesn't wipe the list the user is reading.
    }
    finally {
      // A superseded request must not clear the flag the newest one still owns.
      if (token === requestToken) loading.value = false
    }
  }

  /**
   * Loads one partner's contacts from a clean query — first page, active only.
   * The panel remounts on every tab open (the tab strip is lazy), so this both
   * refreshes the roster and prevents a previous visit's rows from lingering.
   */
  function loadFor(partnerId: string) {
    query.value = { partnerId, isActive: true, pageNumber: 1, pageSize: PAGE_SIZE }
    items.value = []
    return load()
  }

  /** Loads across all partners — same query, no partner filter. */
  function loadAll() {
    query.value = { partnerId: undefined, isActive: true, pageNumber: 1, pageSize: PAGE_SIZE }
    items.value = []
    return load()
  }

  /** Toggles inactive contacts in or out, always returning to the first page. */
  function setActiveFilter(includeInactive: boolean) {
    query.value.isActive = includeInactive ? undefined : true
    query.value.pageNumber = 1
    return load()
  }

  /** Moves within the current result set. The filter is untouched. */
  function setPage({ page }: { page: number }) {
    // The paginator is zero-based; the API is one-based. Page size is fixed, so
    // the event's `rows` is not read — there is no control that could change it,
    // which is also what keeps an arbitrary page size off the wire.
    query.value.pageNumber = page + 1
    return load()
  }

  return {
    items,
    loading,
    totalCount,
    totalPages,
    query,
    includesInactive,
    loadFor,
    loadAll,
    setActiveFilter,
    setPage,
  }
})
