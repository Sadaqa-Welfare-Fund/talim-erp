import { PROJECT_ROUTES } from '../constants/project-routes'
import type { Project, ProjectPage, ProjectsListParams } from '../types/project'

/**
 * Fixed, not a default — there is no control to change it. Every partner detail
 * panel shows five at a time via `AppPaginator`.
 *
 * This is load-bearing beyond consistency: the endpoint has NO pagination
 * validator, so an unbounded page size would return the whole table. With no way
 * to set one, that cannot happen.
 */
const PAGE_SIZE = 5

/**
 * Owns the projects list and the whole query behind it — the same discipline as
 * `useContactsStore`, for the same reason: the filter and the page number are
 * COUPLED. Page 3 of "InProgress" addresses different rows than page 3 of
 * everything, so a filter change that leaves the page number alone lands the
 * user on a page that does not exist in the new result set.
 *
 * `setStatusFilter` resetting the page is that coupling made structural rather
 * than a rule every caller must remember, and it is not a `watch` — a watcher
 * resets one tick later, and the paginator can emit against the stale page in
 * between.
 *
 * The query models the endpoint's FULL filter set even though the partner tab
 * drives only `partnerIds` and `status`, so the standalone `/projects` page adds
 * filters without reshaping this store.
 *
 * PAGE SIZE IS FIXED, and `setPage` does not read the paginator's `rows`, so no
 * arbitrary size reaches the wire. That is a panel decision about how tall this
 * list should be — the endpoint bounds `pageSize` to 1..100 itself and answers a
 * 400 on an overflowing offset, so the fixed size is not the only thing standing
 * between this store and a dumped table.
 */
export const useProjectsStore = defineStore('projects', () => {
  const items = ref<Project[]>([])
  const loading = ref(false)
  const totalCount = ref(0)
  const totalPages = ref(0)

  function emptyQuery(): ProjectsListParams {
    return { pageNumber: 1, pageSize: PAGE_SIZE }
  }

  const query = ref<ProjectsListParams>(emptyQuery())

  const hasStatusFilter = computed(() => query.value.status !== undefined)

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
      const q = query.value
      const page = await api.get<ProjectPage>(PROJECT_ROUTES.list, {
        // Every filter is spread only when set. The endpoint returns 400 for an
        // unparseable status rather than ignoring it, so an unset filter must be
        // absent from the query string, not present and empty.
        //
        // Arrays are passed AS ARRAYS: ofetch serialises them to repeat-key form
        // (`?partnerIds=a&partnerIds=b`), which is what the endpoint binds.
        // Comma-joining does not.
        ...(q.partnerIds?.length ? { partnerIds: q.partnerIds } : {}),
        ...(q.campaignIds?.length ? { campaignIds: q.campaignIds } : {}),
        ...(q.countryIds?.length ? { countryIds: q.countryIds } : {}),
        ...(q.projectTypeIds?.length ? { projectTypeIds: q.projectTypeIds } : {}),
        ...(q.status ? { status: q.status } : {}),
        ...(q.priority ? { priority: q.priority } : {}),
        ...(q.search ? { search: q.search } : {}),
        ...(q.from ? { from: q.from } : {}),
        ...(q.to ? { to: q.to } : {}),
        pageNumber: q.pageNumber,
        pageSize: q.pageSize,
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
   * Loads one partner's projects from a clean query — first page, all statuses.
   * The panel remounts on every tab open (the tab strip is lazy), so this both
   * refreshes the roster and prevents a previous visit's rows from lingering.
   */
  function loadFor(partnerId: string) {
    query.value = { ...emptyQuery(), partnerIds: [partnerId] }
    items.value = []
    return load()
  }

  /**
   * Loads one campaign's projects from a clean query — the twin of `loadFor`,
   * filtering `campaignIds` instead of `partnerIds`. The campaign Projects tab
   * remounts on every open (lazy tab), so this refreshes and clears prior rows.
   */
  function loadForCampaign(campaignId: string) {
    query.value = { ...emptyQuery(), campaignIds: [campaignId] }
    items.value = []
    return load()
  }

  /** Loads across all partners — same query, no partner filter. */
  function loadAll() {
    query.value = emptyQuery()
    items.value = []
    return load()
  }

  /**
   * Narrows to one status, or clears the restriction when given nothing.
   * Always returns to the first page.
   */
  function setStatusFilter(status?: string) {
    query.value.status = status || undefined
    query.value.pageNumber = 1
    return load()
  }

  /** Moves within the current result set. Filters are untouched. */
  function setPage({ page }: { page: number }) {
    // The paginator is zero-based; the API is one-based. Page size is fixed, so
    // the event's `rows` is not read — which is what guarantees this store can
    // never issue the unbounded page size the endpoint would happily serve.
    query.value.pageNumber = page + 1
    return load()
  }

  return {
    items,
    loading,
    totalCount,
    totalPages,
    query,
    hasStatusFilter,
    loadFor,
    loadForCampaign,
    loadAll,
    setStatusFilter,
    setPage,
  }
})
