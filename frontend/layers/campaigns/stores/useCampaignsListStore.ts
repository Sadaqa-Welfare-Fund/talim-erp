import { CAMPAIGN_ROUTES } from '../constants/campaign-routes'
import type { CampaignListItem, CampaignsPage, CampaignStatistics } from '../types/campaign'

/**
 * Owns the campaigns list + paging + filter state, mirroring `usePartnersStore`
 * and `useContactsListStore`: filter refs that components `v-model`, and a store
 * that never fetches on mutation by itself — a component changes a ref, then
 * calls `applyFilters()` (resets to page 1 and refetches). One mutation → one
 * request, explicit and testable.
 *
 * Campaigns add two filters the others lack: an independent `from`/`to` ISO
 * date-window overlap, and an `includeArchived` toggle (the server hides
 * Archived by default; `status=Archived` overrides the toggle, but that
 * precedence is resolved server-side — the client just sends both).
 *
 * The store also holds the stats-strip breakdown. It lives here rather than in
 * a store of its own because the page mounts one store and needs one more pair
 * of fields — but the two halves DO NOT INTERACT: the statistics endpoint takes
 * no parameters, so no filter, page, or toggle on this store touches it.
 */
export const useCampaignsListStore = defineStore('campaignsList', () => {
  const items = ref<CampaignListItem[]>([])
  const loading = ref(false)
  const error = ref<string | null>(null)
  const pageNumber = ref(1)
  const pageSize = ref(20)
  const totalCount = ref(0)
  const totalPages = ref(0)

  // ── Statistics state ────────────────────────────────────────────────────────
  // `null` until the first successful load, never after: a failure keeps the
  // last known breakdown, because a fabricated 0 is indistinguishable from a
  // real one on the very tile a reader checks to ask "is this module empty?".
  const statistics = ref<CampaignStatistics | null>(null)
  const statisticsLoading = ref(false)
  const statisticsError = ref<string | null>(null)

  // ── Filter state ────────────────────────────────────────────────────────────
  const search = ref('')
  const status = ref<string | null>(null)
  const campaignTypeIds = ref<string[]>([])
  // ISO strings so the state stays serialisable/testable; the page bridges the
  // DatePicker's Date to/from ISO.
  const from = ref<string | null>(null)
  const to = ref<string | null>(null)
  const includeArchived = ref(false)
  // AND: a campaign must carry every chosen tag. The server caps the list at 50.
  const tagIds = ref<string[]>([])

  /** Any filter currently narrowing/widening the list. */
  const hasActiveFilters = computed(() =>
    search.value.trim() !== ''
    || status.value != null
    || campaignTypeIds.value.length > 0
    || from.value != null
    || to.value != null
    || includeArchived.value
    || tagIds.value.length > 0,
  )

  /**
   * Assemble the request params, dropping anything empty so a blank filter never
   * hits the wire. `includeArchived` is sent only when `true` — the server
   * defaults to hiding archived, so `false` is the absence of the param.
   */
  function buildParams(): Record<string, unknown> {
    const params: Record<string, unknown> = {
      pageNumber: pageNumber.value,
      pageSize: pageSize.value,
    }
    const term = search.value.trim()
    if (term) params.search = term
    if (status.value != null) params.status = status.value
    if (campaignTypeIds.value.length) params.campaignTypeIds = campaignTypeIds.value
    if (from.value != null) params.from = from.value
    if (to.value != null) params.to = to.value
    if (includeArchived.value) params.includeArchived = true
    if (tagIds.value.length) params.tagIds = tagIds.value
    return params
  }

  async function fetch() {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const page = await api.get<CampaignsPage>(CAMPAIGN_ROUTES.list, buildParams())
      items.value = page.items
      pageNumber.value = page.page
      pageSize.value = page.pageSize
      totalCount.value = page.totalCount
      totalPages.value = page.totalPages
    }
    catch (e) {
      // useApi already surfaces a toast; keep whatever we hold so a failed page
      // change doesn't wipe the list the user is reading.
      error.value = e instanceof Error ? e.message : 'Failed to load campaigns'
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Load the status breakdown. Called on page mount and NOWHERE ELSE — not from
   * `fetch`, `applyFilters`, `setPage` or `resetFilters`, none of which can move
   * these numbers.
   *
   * NO PARAMS ARGUMENT, deliberately: the endpoint reads none, and sending the
   * filter object anyway would tell the next reader the tiles are filtered.
   *
   * NO CACHE AND NO DEDUPE, equally deliberately. With no parameters any
   * identity guard has a CONSTANT key, so the second call would be skipped and
   * every one after it — the tiles would freeze for the life of the store while
   * still looking plausible. Re-mount is the freshness mechanism: archive a
   * campaign on its detail page, come back, and the numbers correct themselves.
   */
  async function fetchStatistics() {
    statisticsLoading.value = true
    statisticsError.value = null
    try {
      const api = useApi()
      statistics.value = await api.get<CampaignStatistics>(CAMPAIGN_ROUTES.statistics)
    }
    catch (e) {
      // useApi already toasted; hold the message for state and keep whatever
      // breakdown is on screen.
      statisticsError.value = e instanceof Error ? e.message : 'Failed to load campaign statistics'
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
   * The phone list's Load more: the next page APPENDED, filters unchanged.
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
      const page = await api.get<CampaignsPage>(CAMPAIGN_ROUTES.list, {
        ...buildParams(),
        pageNumber: pageNumber.value + 1,
      })
      items.value = [...items.value, ...page.items]
      pageNumber.value = page.page
      totalCount.value = page.totalCount
      totalPages.value = page.totalPages
    }
    catch {
      // useApi already toasted; the rows and page stay so Load more can retry.
    }
    finally {
      loadingMore.value = false
    }
  }

  /** Apply the current filter state, landing back on page 1. */
  function applyFilters() {
    pageNumber.value = 1
    return fetch()
  }

  /** Clear every filter, then reload page 1. */
  function resetFilters() {
    search.value = ''
    status.value = null
    campaignTypeIds.value = []
    from.value = null
    to.value = null
    includeArchived.value = false
    tagIds.value = []
    return applyFilters()
  }

  return {
    items, loading, error, pageNumber, pageSize, totalCount, totalPages,
    statistics, statisticsLoading, statisticsError,
    loadingMore, hasMore,
    search, status, campaignTypeIds, from, to, includeArchived, tagIds,
    hasActiveFilters,
    fetch, fetchStatistics, setPage, loadMore, applyFilters, resetFilters,
  }
})
