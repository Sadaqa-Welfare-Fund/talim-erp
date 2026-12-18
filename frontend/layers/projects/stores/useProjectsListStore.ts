import { PROJECT_ROUTES } from '../constants/project-routes'
import type { Project, ProjectPage, ProjectStatistics } from '../types/project'

/**
 * Owns the GLOBAL projects list + paging + filter state, mirroring
 * `useCampaignsListStore` / `usePartnersStore`: filter refs that components
 * `v-model`, and a store that never fetches on mutation by itself — a component
 * changes a ref, then calls `applyFilters()`. One mutation → one request.
 *
 * Separate from the panel `useProjectsStore` (fixed page size 5, panel-shaped
 * API), the same split Contacts makes. PAGE SIZE IS A PRODUCT CHOICE here rather
 * than a guard: this store issues 10/20/50 because those are the useful list
 * densities, and the endpoint bounds `pageSize` to 1..100 on its own besides.
 *
 * Enum filters (`status`, `priority`) are sent by NAME and MUST be omitted when
 * empty — the endpoint 400s on an unparseable enum rather than ignoring it.
 */
export const useProjectsListStore = defineStore('projectsList', () => {
  const items = ref<Project[]>([])
  const loading = ref(false)
  const error = ref<string | null>(null)
  const pageNumber = ref(1)
  const pageSize = ref(20)
  const totalCount = ref(0)
  const totalPages = ref(0)

  // ── Statistics state ──────────────────────────────────────────────────────
  // The strip's figures. They share this store's lifecycle and NOTHING ELSE:
  // the endpoint takes no parameters, so no filter here can move them.
  //
  // `null` until the first successful load, never after — a failure keeps the
  // last known figures, because a fabricated 0 is indistinguishable from a real
  // one on the very tile a reader checks to ask whether the module is empty.
  const statistics = ref<ProjectStatistics | null>(null)
  const statisticsLoading = ref(false)
  const statisticsError = ref<string | null>(null)

  // ── Filter state ────────────────────────────────────────────────────────────
  const search = ref('')
  const status = ref<string | null>(null)
  const priority = ref<string | null>(null)
  const projectTypeIds = ref<string[]>([])
  const countryIds = ref<string[]>([])
  const from = ref<string | null>(null)
  const to = ref<string | null>(null)
  // AND: a project must carry every chosen tag. The server caps the list at 50.
  const tagIds = ref<string[]>([])

  const hasActiveFilters = computed(() =>
    search.value.trim() !== ''
    || status.value != null
    || priority.value != null
    || projectTypeIds.value.length > 0
    || countryIds.value.length > 0
    || from.value != null
    || to.value != null
    || tagIds.value.length > 0,
  )

  function buildParams(): Record<string, unknown> {
    const params: Record<string, unknown> = {
      pageNumber: pageNumber.value,
      pageSize: pageSize.value,
    }
    const term = search.value.trim()
    if (term) params.search = term
    // Enum by name; never blank (endpoint 400s on unparseable).
    if (status.value != null) params.status = status.value
    if (priority.value != null) params.priority = priority.value
    // Arrays → repeat-key form (ofetch); comma-joined does not bind.
    if (projectTypeIds.value.length) params.projectTypeIds = projectTypeIds.value
    if (countryIds.value.length) params.countryIds = countryIds.value
    if (from.value != null) params.from = from.value
    if (to.value != null) params.to = to.value
    if (tagIds.value.length) params.tagIds = tagIds.value
    return params
  }

  async function fetch() {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const page = await api.get<ProjectPage>(PROJECT_ROUTES.list, buildParams())
      items.value = page.items
      pageNumber.value = page.page
      pageSize.value = page.pageSize
      totalCount.value = page.totalCount
      totalPages.value = page.totalPages
    }
    catch (e) {
      // useApi already surfaces a toast; keep whatever we hold so a failed page
      // change doesn't wipe the list the user is reading.
      error.value = e instanceof Error ? e.message : 'Failed to load projects'
    }
    finally {
      loading.value = false
    }
  }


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
    if (one(query.priority)) priority.value = String(query.priority)
    if (query.projectTypeIds) projectTypeIds.value = many(query.projectTypeIds)
    if (query.countryIds) countryIds.value = many(query.countryIds)
    if (query.tagIds) tagIds.value = many(query.tagIds)
    if (one(query.from)) from.value = String(query.from)
    if (one(query.to)) to.value = String(query.to)
  }

  /**
   * Load the strip's figures. Called on page mount and NOWHERE ELSE — not from
   * `fetch`, `applyFilters`, `setPage` or `resetFilters`, none of which can move
   * numbers computed over every project.
   *
   * NO PARAMS ARGUMENT: the endpoint reads none, and it IGNORES unknown keys
   * rather than rejecting them, so a client that forwarded this store's filters
   * would keep getting 200s with unchanged figures — silently wrong.
   *
   * NO CACHE, and here that is a correctness rule rather than hygiene:
   * `delayed` is computed against the SERVER'S CLOCK, so a cached response is
   * not a stale-but-true figure, it is a claim about the present computed in the
   * past. Re-mount is the freshness mechanism.
   */
  async function fetchStatistics() {
    statisticsLoading.value = true
    statisticsError.value = null
    try {
      const api = useApi()
      statistics.value = await api.get<ProjectStatistics>(PROJECT_ROUTES.statistics)
    }
    catch (e) {
      // useApi already toasted; hold the message and keep what is on screen.
      statisticsError.value = e instanceof Error ? e.message : 'Failed to load project statistics'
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
   * The phone list's Load more: the next page APPENDED under the rows already
   * shown, filters unchanged.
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
      const page = await api.get<ProjectPage>(PROJECT_ROUTES.list, {
        ...buildParams(),
        pageNumber: pageNumber.value + 1,
      })
      items.value = [...items.value, ...page.items]
      pageNumber.value = page.page
      totalCount.value = page.totalCount
      totalPages.value = page.totalPages
    }
    catch {
      // useApi already toasted; the rows and the page stay as they were.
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
    priority.value = null
    projectTypeIds.value = []
    countryIds.value = []
    from.value = null
    to.value = null
    tagIds.value = []
    return applyFilters()
  }

  return {
    items, loading, error, pageNumber, pageSize, totalCount, totalPages,
    statistics, statisticsLoading, statisticsError,
    loadingMore, hasMore,
    search, status, priority, projectTypeIds, countryIds, from, to, tagIds,
    hasActiveFilters,
    fetch, fetchStatistics, setPage, loadMore, applyFilters, resetFilters, hydrateFromQuery,
  }
})
