import { SEARCH_ROUTES } from '../constants/search-routes'
import type { SearchEntityType, SearchFacets, SearchFilter, SearchFilterValue, SearchHit, SearchRequest, SearchResponse, SearchSort } from '../types/search'
import { parseSearchPageQuery, searchPageLocation } from '../utils/search-url'
import { canToggleTopLevelValue, hasTopLevelValue, toggleTopLevelValue } from '../utils/filter-edit'

/** Rows per page the results page opens at. */
export const SEARCH_PAGE_SIZE = 20
/** The backend refuses `pageNumber × pageSize` beyond this many rows. */
export const SEARCH_MAX_DEPTH = 1000

/**
 * useSearchStore — the `/search` page: query, type selection, sort, page and
 * filter tree, and the last answer from `POST /api/srm/search`.
 *
 * The list-store pattern (`useNotesListStore`): the page changes a ref, then
 * calls `applyFilters()` (first page) or `setPage()`. One user action → one
 * request. `toQuery()` / `fromQuery()` are the URL's view of the same state,
 * so the page can keep `?q=&types=&sort=&page=&filter=` in step with it.
 *
 * UNSET MEANS OMITTED: the request refuses unknown members, and every member
 * has a default. `sort` is sent only when it changes the outcome — `updated`
 * with a query (relevance is the default there, and without a query the
 * backend orders by update anyway).
 *
 * Stale answers are dropped by sequence number, as in the palette.
 */
export const useSearchStore = defineStore('search', () => {
  // ── State the reader sets ─────────────────────────────────────────────────
  const q = ref('')
  const types = ref<SearchEntityType[]>([])
  /** The reader's choice; null = the backend's default. */
  const sort = ref<SearchSort | null>(null)
  const pageNumber = ref(1)
  const pageSize = ref(SEARCH_PAGE_SIZE)
  const filter = ref<SearchFilter | null>(null)

  // ── The answer ────────────────────────────────────────────────────────────
  const items = ref<SearchHit[]>([])
  const totalCount = ref(0)
  const totalPages = ref(0)
  const facets = ref<SearchFacets | null>(null)
  const ignoredTypes = ref<string[]>([])
  const loading = ref(false)
  const failed = ref(false)
  /** At least one answer arrived. */
  const answered = ref(false)
  /**
   * Names for the ids a filter holds (tags, countries, users, records), so the
   * filter rows and the "Reads as" sentence print words. Filled from each
   * answer's facets and by whatever picks a value.
   */
  const labels = ref<Record<string, string>>({})
  function rememberLabels(entries: Record<string, string>): void {
    labels.value = { ...labels.value, ...entries }
  }

  /** The URL query of the last request sent: what the address bar should say. */
  const requestedQuery = ref<Record<string, string> | null>(null)

  const hasQuery = computed(() => q.value.trim() !== '')
  const canSortByRelevance = hasQuery
  const effectiveSort = computed<SearchSort>(() =>
    sort.value === 'updated' || !hasQuery.value ? 'updated' : 'relevance',
  )
  /** What the pager may offer: the backend stops at 1000 rows deep. */
  const pageableCount = computed(() => Math.min(totalCount.value, SEARCH_MAX_DEPTH))
  const hasActiveFilters = computed(() => hasQuery.value || types.value.length > 0 || filter.value !== null)

  function buildRequest(): SearchRequest {
    const body: SearchRequest = {}
    if (hasQuery.value) body.q = q.value.trim()
    if (types.value.length) body.types = [...types.value]
    if (hasQuery.value && effectiveSort.value === 'updated') body.sort = 'updated'
    body.pageNumber = pageNumber.value
    body.pageSize = pageSize.value
    if (filter.value) body.filter = filter.value
    return body
  }

  let seq = 0

  async function fetch(): Promise<void> {
    const mine = ++seq
    loading.value = true
    requestedQuery.value = toQuery()
    try {
      const res = await useApi().post<SearchResponse>(SEARCH_ROUTES.search, buildRequest() as Record<string, unknown>)
      if (mine !== seq) return
      items.value = res.items
      totalCount.value = res.totalCount
      totalPages.value = res.totalPages
      facets.value = res.facets
      ignoredTypes.value = res.ignoredTypes
      const named: Record<string, string> = {}
      for (const b of [...res.facets.tags, ...res.facets.countries, ...res.facets.responsible]) named[b.id] = b.name
      rememberLabels(named)
      failed.value = false
      answered.value = true
    }
    catch {
      // useApi has toasted the reason; keep the rows the reader is looking at.
      if (mine === seq) failed.value = true
    }
    finally {
      if (mine === seq) loading.value = false
    }
  }

  function applyFilters(): Promise<void> {
    pageNumber.value = 1
    return fetch()
  }

  function setPage(next: { pageNumber: number, pageSize: number }): Promise<void> {
    pageNumber.value = next.pageNumber
    pageSize.value = next.pageSize
    return fetch()
  }

  function setTypes(next: readonly SearchEntityType[]): Promise<void> {
    types.value = [...next]
    return applyFilters()
  }

  function setSort(next: SearchSort | null): Promise<void> {
    sort.value = next
    return applyFilters()
  }

  function setFilter(next: SearchFilter | null): Promise<void> {
    filter.value = next
    return applyFilters()
  }

  // ── Facets → filter ───────────────────────────────────────────────────────

  const isFacetOn = (field: string, value: SearchFilterValue) => hasTopLevelValue(filter.value, field, value)
  const canToggleFacet = (field: string, value: SearchFilterValue) => canToggleTopLevelValue(filter.value, field, value)

  /** Ticking a facet bucket adds "and <field> is <value>" to the filter; ticking it again takes it out. */
  function toggleFacet(field: string, value: SearchFilterValue): Promise<void> {
    return setFilter(toggleTopLevelValue(filter.value, field, value))
  }

  // ── URL ───────────────────────────────────────────────────────────────────

  function toQuery(): Record<string, string> {
    return searchPageLocation({ q: q.value, types: types.value, sort: sort.value, page: pageNumber.value, filter: filter.value }).query
  }

  function fromQuery(query: Record<string, unknown>): void {
    const parsed = parseSearchPageQuery(query)
    q.value = parsed.q
    types.value = parsed.types
    sort.value = parsed.sort
    pageNumber.value = parsed.page
    filter.value = parsed.filter
  }

  return {
    q, types, sort, pageNumber, pageSize, filter,
    items, totalCount, totalPages, facets, ignoredTypes, loading, failed, answered, requestedQuery, labels, rememberLabels,
    hasQuery, canSortByRelevance, effectiveSort, pageableCount, hasActiveFilters,
    buildRequest, fetch, applyFilters, setPage, setTypes, setSort, setFilter,
    isFacetOn, canToggleFacet, toggleFacet, toQuery, fromQuery,
  }
})
