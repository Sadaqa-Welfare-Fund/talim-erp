import { CONTACT_ROUTES } from '../constants/contact-routes'
import type { Contact, ContactPage, ContactStatistics } from '../types/contact'

/** The directory's status on load and after Reset: active contacts only. */
export const DEFAULT_IS_ACTIVE = true

/**
 * Owns the GLOBAL contacts list — the standalone `/contacts` directory — with
 * its own paging + filter state. Deliberately separate from `useContactsStore`,
 * which serves a partner's roster panel with a fixed page size of 5, an
 * `isActive` toggle, and a `partnerId` scope. The two query models are genuinely
 * different, so they are two stores — the same split Partners makes between its
 * list store and its single-partner store.
 *
 * Mirrors `usePartnersStore`: filter refs that components `v-model`, and a
 * store that never fetches on mutation by itself. A component changes a ref,
 * then calls `applyFilters()` (resets to page 1 and refetches). One mutation →
 * one request, explicit and testable.
 *
 * NOTE on status: this store filters on the `isActive` boolean — the same param
 * the panel `useContactsStore` uses, so the two contacts surfaces are
 * consistent. (An earlier API doc suggested a `status=Active|Inactive` enum
 * string; that was wrong for this endpoint — the backend accepts `isActive`.)
 * `isActive` is tri-state: true = active only, false = inactive only,
 * undefined = all (param omitted).
 */
export const useContactsListStore = defineStore('contactsList', () => {
  const items = ref<Contact[]>([])
  const loading = ref(false)
  const error = ref<string | null>(null)
  const pageNumber = ref(1)
  const pageSize = ref(20)
  const totalCount = ref(0)
  const totalPages = ref(0)

  // ── Statistics state ──────────────────────────────────────────────────────
  // The strip's counts. They share this store's lifecycle and NOTHING ELSE: the
  // endpoint takes no parameters, so no filter here can move them.
  //
  // `null` until the first successful load, never after — a failure keeps the
  // last known figures, because a fabricated 0 is indistinguishable from a real
  // one on the very tile a reader checks to ask whether the module is empty.
  const statistics = ref<ContactStatistics | null>(null)
  const statisticsLoading = ref(false)
  const statisticsError = ref<string | null>(null)

  // ── Filter state ────────────────────────────────────────────────────────────
  // Name search + active state, plus multi-value country/language catalogue
  // filters. `isActive` is tri-state: true (active only), false (inactive only),
  // undefined (all — param omitted). DEFAULT IS ACTIVE ONLY: the directory
  // opens on active contacts, and Reset returns there, so `true` is the
  // baseline, not a filter. `countryIds`/`languageIds` are sent as repeated
  // query keys; empty arrays are omitted.
  const search = ref('')
  const isActive = ref<boolean | undefined>(DEFAULT_IS_ACTIVE)
  const countryIds = ref<string[]>([])
  const languageIds = ref<string[]>([])
  // AND: a contact must carry every chosen tag. The server caps the list at 50.
  const tagIds = ref<string[]>([])

  /** Any filter moved off its default (Active is the default, not a filter). */
  const hasActiveFilters = computed(() =>
    search.value.trim() !== ''
    || isActive.value !== DEFAULT_IS_ACTIVE
    || countryIds.value.length > 0
    || languageIds.value.length > 0
    || tagIds.value.length > 0,
  )

  /**
   * Assemble the request params from paging + filter state, dropping anything
   * empty (`''`, `null`) so a blank filter never hits the wire.
   */
  function buildParams(): Record<string, unknown> {
    const params: Record<string, unknown> = {
      pageNumber: pageNumber.value,
      pageSize: pageSize.value,
    }
    const term = search.value.trim()
    if (term) params.search = term
    if (isActive.value !== undefined) params.isActive = isActive.value
    // ofetch serialises arrays as repeated keys (countryIds=a&countryIds=b),
    // which the endpoint accepts.
    if (countryIds.value.length) params.countryIds = countryIds.value
    if (languageIds.value.length) params.languageIds = languageIds.value
    if (tagIds.value.length) params.tagIds = tagIds.value
    return params
  }

  async function fetch() {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const page = await api.get<ContactPage>(CONTACT_ROUTES.list, buildParams())
      items.value = page.items
      pageNumber.value = page.page
      pageSize.value = page.pageSize
      totalCount.value = page.totalCount
      totalPages.value = page.totalPages
    }
    catch (e) {
      // useApi already surfaces a toast; record the message and keep whatever we
      // hold so a failed page change doesn't wipe the list the user is reading.
      error.value = e instanceof Error ? e.message : 'Failed to load contacts'
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Load the strip's counts. Called on page mount and NOWHERE ELSE — not from
   * `fetch`, `applyFilters`, `setPage` or `resetFilters`, none of which can move
   * numbers computed over every contact.
   *
   * NO PARAMS ARGUMENT: the endpoint reads none, and it IGNORES unknown keys
   * rather than rejecting them, so a client that forwarded this store's filters
   * would keep getting 200s with unchanged figures — silently wrong.
   *
   * NO CACHE AND NO DEDUPE: with no parameters an identity guard has a constant
   * key, so every call after the first would be skipped and the figures would
   * freeze for the life of the store. Re-mount is the freshness mechanism.
   */
  async function fetchStatistics() {
    statisticsLoading.value = true
    statisticsError.value = null
    try {
      const api = useApi()
      statistics.value = await api.get<ContactStatistics>(CONTACT_ROUTES.statistics)
    }
    catch (e) {
      // useApi already toasted; hold the message and keep what is on screen.
      statisticsError.value = e instanceof Error ? e.message : 'Failed to load contact statistics'
    }
    finally {
      statisticsLoading.value = false
    }
  }

  /** Move to a specific page/size (paginator) without touching filters. */
  function setPage(next: { pageNumber: number, pageSize: number }) {
    pageNumber.value = next.pageNumber
    pageSize.value = next.pageSize
    return fetch()
  }

  /**
   * The phone list's "Load more": fetch the next page and APPEND it, so the
   * rows already read stay where the reader left them.
   *
   * Its own `loadingMore` flag, not `loading`: the list's loading state blanks
   * the rows, which is exactly what appending must not do. A failure keeps the
   * rows and the page number (useApi has toasted), so the button can try again.
   */
  const loadingMore = ref(false)
  const hasMore = computed(() => pageNumber.value < totalPages.value)

  async function loadMore() {
    if (!hasMore.value || loadingMore.value) return
    loadingMore.value = true
    try {
      const api = useApi()
      const page = await api.get<ContactPage>(CONTACT_ROUTES.list, {
        ...buildParams(),
        pageNumber: pageNumber.value + 1,
      })
      items.value = [...items.value, ...page.items]
      pageNumber.value = page.page
      totalCount.value = page.totalCount
      totalPages.value = page.totalPages
    }
    catch {
      // Toasted by useApi; the rows and page stay, the button stays.
    }
    finally {
      loadingMore.value = false
    }
  }

  /**
   * Apply the current filter state: any filter change lands the user back on
   * page 1, because the page they were on may not exist for the new result set.
   */
  function applyFilters() {
    pageNumber.value = 1
    return fetch()
  }

  /** Return every filter to its default (status → Active), then reload page 1. */
  function resetFilters() {
    search.value = ''
    isActive.value = DEFAULT_IS_ACTIVE
    countryIds.value = []
    languageIds.value = []
    tagIds.value = []
    return applyFilters()
  }

  return {
    items, loading, error, pageNumber, pageSize, totalCount, totalPages,
    statistics, statisticsLoading, statisticsError,
    loadingMore, hasMore,
    search, isActive, countryIds, languageIds, tagIds,
    hasActiveFilters,
    fetch, fetchStatistics, setPage, loadMore, applyFilters, resetFilters,
  }
})
