import { PARTNER_ROUTES } from '../constants/partner-routes'
import type {
  PartnerListItem,
  PartnerSortBy,
  PartnersListParams,
  PartnersPage,
  PartnerStatistics,
  SortDirection,
} from '../types/partner'

/**
 * Owns the partners list + paging + filter state. Calls `useApi()` directly (no
 * repository seam) — HTTP errors are surfaced/handled centrally by `useApi`;
 * this store records a message and leaves the list empty rather than throwing.
 *
 * Filter state lives here as writable refs so components can `v-model` them. The
 * store never fetches on mutation by itself: a component changes a ref, then
 * calls `applyFilters()` (which resets to page 1 and refetches). This keeps the
 * "one mutation → one request" boundary explicit and testable.
 */
export const usePartnersStore = defineStore('partners', () => {
  const items = ref<PartnerListItem[]>([])
  const loading = ref(false)
  const error = ref<string | null>(null)
  const pageNumber = ref(1)
  const pageSize = ref(20)
  const totalCount = ref(0)
  const totalPages = ref(0)

  // ── Statistics state ──────────────────────────────────────────────────────
  // The portfolio counts behind the strip and the breakdown. They share this
  // store's lifecycle and NOTHING ELSE: the endpoint takes no parameters, so
  // none of the eleven filters below can move them.
  //
  // `null` until the first successful load, never after — a failure keeps the
  // last known figures, because a fabricated 0 is indistinguishable from a real
  // one on the very tile a reader checks to ask whether the portfolio is empty.
  const statistics = ref<PartnerStatistics | null>(null)
  const statisticsLoading = ref(false)
  const statisticsError = ref<string | null>(null)

  // ── Filter state ──────────────────────────────────────────────────────────
  // Core (always visible). status/riskLevel hold the enum NAME the API wants.
  const search = ref('')
  const status = ref<string | null>(null)
  const riskLevel = ref<string | null>(null)
  // Single-value in the UI; sent as a one-element `partnerTypeIds` (OR array).
  const partnerTypeId = ref<string | null>(null)
  // Advanced (popover). Tri-state: undefined = "don't filter".
  const mouSigned = ref<boolean | undefined>(undefined)
  const countryIds = ref<string[]>([])
  const languageIds = ref<string[]>([])
  const servedProgramAreaIds = ref<string[]>([])
  const judgedProgramAreaIds = ref<string[]>([])
  const redFlagIds = ref<string[]>([])
  const tagIds = ref<string[]>([])
  // Typed and hydratable, deliberately without a control — see the params type.
  const approvedForNewProjects = ref<boolean | undefined>(undefined)

  // ── Order ─────────────────────────────────────────────────────────────────
  // A THIRD AXIS, not a twelfth filter. Null until the user chooses, so an
  // untouched list sends nothing and gets the endpoint's own default.
  const sortBy = ref<PartnerSortBy | null>(null)
  const sortDirection = ref<SortDirection | null>(null)

  /**
   * Adopt filters a caller put in the URL, so a dashboard figure — or a link
   * someone pasted into chat — opens the list already narrowed.
   *
   * Only keys this list actually supports are read, and an unrecognised or
   * unparseable one is IGNORED rather than throwing: a stale link should degrade
   * to an unfiltered list, not to a broken page. Nothing here fetches; the page
   * calls `fetch()` once, after this has run.
   */
  function hydrateFromQuery(query: Record<string, unknown>) {
    const one = (v: unknown) => (typeof v === 'string' && v.trim() ? v : null)
    const many = (v: unknown) =>
      (Array.isArray(v) ? v : [v]).filter((x): x is string => typeof x === 'string' && !!x)

    if (one(query.search)) search.value = String(query.search)
    if (one(query.status)) status.value = String(query.status)
    if (one(query.riskLevel)) riskLevel.value = String(query.riskLevel)
    if (one(query.partnerTypeId)) partnerTypeId.value = String(query.partnerTypeId)
    // Tri-state: only the two explicit spellings set it; anything else is "either".
    if (query.mouSigned === 'true') mouSigned.value = true
    if (query.mouSigned === 'false') mouSigned.value = false
    if (query.approvedForNewProjects === 'true') approvedForNewProjects.value = true
    if (query.approvedForNewProjects === 'false') approvedForNewProjects.value = false
    if (query.countryIds) countryIds.value = many(query.countryIds)
    if (query.languageIds) languageIds.value = many(query.languageIds)
    // The store has held these two refs all along and never read them back off a
    // link, so a dashboard figure narrowed by programme area opened unfiltered.
    if (query.servedProgramAreaIds) servedProgramAreaIds.value = many(query.servedProgramAreaIds)
    if (query.judgedProgramAreaIds) judgedProgramAreaIds.value = many(query.judgedProgramAreaIds)
    if (query.redFlagIds) redFlagIds.value = many(query.redFlagIds)
    if (query.tagIds) tagIds.value = many(query.tagIds)

    // Order. Validated against the unions rather than trusted: an unrecognised
    // `sortBy` falls back server-side WITHOUT erroring, so a bad link would
    // otherwise put a value in the control that the list does not actually obey.
    if (query.sortBy === 'name' || query.sortBy === 'assessmentScore') {
      sortBy.value = query.sortBy
    }
    if (query.sortDirection === 'asc' || query.sortDirection === 'desc') {
      sortDirection.value = query.sortDirection
    }
  }

  /**
   * HYDRATION IS ONE-WAY. Nothing here writes back to the query string, and no
   * list page in this app does — a link is read on arrival and never produced.
   * So a reload loses the order exactly as it already loses every filter, and
   * ordering is not made the sole exception to that.
   */

  /**
   * Any filter (search, core, or advanced) currently narrowing the list.
   *
   * ORDER IS DELIBERATELY ABSENT. It narrows nothing — a list ordered by score
   * holds exactly the partners an unordered one holds — and this computed drives
   * both the reset control and the choice of empty state. Counting the order
   * here would show "no partners match your filters" over an empty portfolio,
   * which is false and points the reader at a filter they never set.
   */
  const hasActiveFilters = computed(() =>
    search.value.trim() !== ''
    || status.value != null
    || riskLevel.value != null
    || partnerTypeId.value != null
    || mouSigned.value !== undefined
    || countryIds.value.length > 0
    || languageIds.value.length > 0
    || servedProgramAreaIds.value.length > 0
    || judgedProgramAreaIds.value.length > 0
    || redFlagIds.value.length > 0
    || tagIds.value.length > 0
    || approvedForNewProjects.value !== undefined,
  )

  /**
   * Assemble the request params from paging + filter state, dropping anything
   * empty (`''`, `null`, `undefined`, `[]`) so a blank filter never hits the
   * wire. `ofetch` serialises arrays as repeated keys, which the endpoint accepts.
   */
  function buildParams(): PartnersListParams {
    const params: PartnersListParams = {
      pageNumber: pageNumber.value,
      pageSize: pageSize.value,
    }
    const term = search.value.trim()
    if (term) params.search = term
    if (status.value != null) params.status = status.value
    if (riskLevel.value != null) params.riskLevel = riskLevel.value
    if (mouSigned.value !== undefined) params.mouSigned = mouSigned.value
    if (approvedForNewProjects.value !== undefined) {
      params.approvedForNewProjects = approvedForNewProjects.value
    }
    if (partnerTypeId.value != null) params.partnerTypeIds = [partnerTypeId.value]
    if (countryIds.value.length) params.countryIds = countryIds.value
    if (languageIds.value.length) params.languageIds = languageIds.value
    if (servedProgramAreaIds.value.length) params.servedProgramAreaIds = servedProgramAreaIds.value
    if (judgedProgramAreaIds.value.length) params.judgedProgramAreaIds = judgedProgramAreaIds.value
    if (redFlagIds.value.length) params.redFlagIds = redFlagIds.value
    if (tagIds.value.length) params.tagIds = tagIds.value
    // Order, only once chosen — the same strip-what-is-empty rule the filters
    // follow, so the endpoint's default is expressed by silence rather than by
    // restating it on the wire.
    if (sortBy.value != null) params.sortBy = sortBy.value
    if (sortDirection.value != null) params.sortDirection = sortDirection.value
    return params
  }

  async function fetch() {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const page = await api.get<PartnersPage>(
        PARTNER_ROUTES.list,
        buildParams() as unknown as Record<string, unknown>,
      )
      items.value = page.items
      pageNumber.value = page.page
      pageSize.value = page.pageSize
      totalCount.value = page.totalCount
      totalPages.value = page.totalPages
    }
    catch (e) {
      // useApi already surfaces a toast; record the message so the page can
      // show a state later. Do not rethrow — the list just stays empty.
      error.value = e instanceof Error ? e.message : 'Failed to load partners'
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Load the portfolio counts. Called on page mount and NOWHERE ELSE — not from
   * `fetch`, `applyFilters`, `setPage` or `resetFilters`, none of which can move
   * numbers computed over every partner.
   *
   * NO PARAMS ARGUMENT: the endpoint reads none, and it IGNORES unknown keys
   * rather than rejecting them, so a client that forwarded this store's eleven
   * filters would keep getting 200s with unchanged figures — silently wrong.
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
      statistics.value = await api.get<PartnerStatistics>(PARTNER_ROUTES.statistics)
    }
    catch (e) {
      // useApi already toasted; hold the message and keep what is on screen.
      statisticsError.value = e instanceof Error ? e.message : 'Failed to load partner statistics'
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
      const page = await api.get<PartnersPage>(PARTNER_ROUTES.list, {
        ...buildParams(),
        pageNumber: pageNumber.value + 1,
      } as unknown as Record<string, unknown>)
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

  /**
   * Change the order and reload from page 1.
   *
   * MIRRORS `applyFilters` rather than watching the refs, keeping the store's
   * one-mutation-one-request boundary: a component sets the order through this
   * and gets exactly one fetch.
   *
   * The page reset is not incidental. Page 4 of a name-ordered list and page 4
   * of a score-ordered one share no rows, so carrying the number over keeps a
   * figure and loses the position it named.
   */
  function setSort(next: { sortBy: PartnerSortBy | null, sortDirection: SortDirection | null }) {
    sortBy.value = next.sortBy
    sortDirection.value = next.sortDirection
    pageNumber.value = 1
    return fetch()
  }

  /**
   * Clear search + every core and advanced filter, then reload page 1.
   *
   * THE ORDER SURVIVES, and that is a decision rather than an oversight. This
   * control says FILTERS; the user chose the order through a separate one, and
   * reverting it here would undo something they never asked to undo.
   */
  function resetFilters() {
    search.value = ''
    status.value = null
    riskLevel.value = null
    partnerTypeId.value = null
    mouSigned.value = undefined
    countryIds.value = []
    languageIds.value = []
    servedProgramAreaIds.value = []
    judgedProgramAreaIds.value = []
    redFlagIds.value = []
    tagIds.value = []
    approvedForNewProjects.value = undefined
    return applyFilters()
  }

  return {
    items, loading, error, pageNumber, pageSize, totalCount, totalPages,
    loadingMore, hasMore,
    // statistics
    statistics, statisticsLoading, statisticsError,
    // filter state
    search, status, riskLevel, partnerTypeId, mouSigned, approvedForNewProjects,
    countryIds, languageIds, servedProgramAreaIds, judgedProgramAreaIds, redFlagIds, tagIds,
    hasActiveFilters,
    // order — not a filter; see `hasActiveFilters`
    sortBy, sortDirection,
    // actions
    fetch, fetchStatistics, setPage, loadMore, applyFilters, setSort, resetFilters, hydrateFromQuery,
  }
})
