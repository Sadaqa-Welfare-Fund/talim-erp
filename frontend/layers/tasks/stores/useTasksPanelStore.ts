import { TASK_ROUTES } from '../constants/task-routes'
import type { TaskListItem, TaskPage, TasksListParams } from '../types/task'

/**
 * Fixed, not a default — there is no control to change it. Every detail panel in
 * the app shows five at a time via `AppPaginator`.
 */
const PAGE_SIZE = 5

/**
 * Owns the task roster embedded in another record's detail page, and the whole
 * query behind it. One loader per owner kind — `loadForProject`,
 * `loadForCampaign`, `loadForContact`, `loadForPartner` — over one `load()`,
 * exactly as `useProjectsStore` pairs `loadFor` and `loadForCampaign`. All four
 * owner kinds are now covered.
 *
 * SEPARATE FROM `useTasksListStore` ON PURPOSE, and not for tidiness. That store
 * is a singleton whose `scope` defaults to `'mine'`, resolving to
 * `assigneeUserIds: [caller id]`. A panel sharing it would show only the caller's
 * own tasks on the project — with NO control on screen to reveal the restriction,
 * because the scope Select lives on the list page. Someone would open the tab,
 * see three tasks instead of twenty, and have no way to tell why. The leak runs
 * the other way too: `projectIds` would stay set on the store after navigating
 * back to `/tasks`, silently narrowing the global list.
 *
 * So this store carries NO SCOPE CONCEPT AT ALL — not defaulted to `'all'`; the
 * axis simply does not exist in a roster that is already scoped by its owner.
 *
 * The filter and the page number are COUPLED in one `query`, the same discipline
 * `useProjectsStore` keeps, for the same reason: page 3 of "InProgress" addresses
 * different rows than page 3 of everything, so a filter change that leaves the
 * page number alone lands the caller on a page that does not exist in the new
 * result set. `setStatusFilter` resetting the page is that coupling made
 * structural rather than a rule every caller must remember — and it is not a
 * `watch`, because a watcher resets one tick later and the paginator can emit
 * against the stale page in between.
 */
export const useTasksPanelStore = defineStore('tasksPanel', () => {
  const items = ref<TaskListItem[]>([])
  const loading = ref(false)
  const totalCount = ref(0)
  const totalPages = ref(0)

  function emptyQuery(): TasksListParams {
    return { pageNumber: 1, pageSize: PAGE_SIZE }
  }

  const query = ref<TasksListParams>(emptyQuery())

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
      const page = await api.get<TaskPage>(TASK_ROUTES.list, {
        // Each filter is spread only when set. The endpoint returns 400 for an
        // unparseable status rather than ignoring it, so an unset filter must be
        // absent from the query string, not present and empty.
        //
        // Arrays are passed AS ARRAYS: ofetch serialises them to repeat-key form
        // (`?projectIds=a`), which is what the endpoint binds.
        ...(q.partnerIds?.length ? { partnerIds: q.partnerIds } : {}),
        ...(q.projectIds?.length ? { projectIds: q.projectIds } : {}),
        ...(q.campaignIds?.length ? { campaignIds: q.campaignIds } : {}),
        ...(q.contactIds?.length ? { contactIds: q.contactIds } : {}),
        ...(q.status ? { status: q.status } : {}),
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
      // failed page change doesn't wipe the roster the user is reading.
    }
    finally {
      // A superseded request must not clear the flag the newest one still owns.
      if (token === requestToken) loading.value = false
    }
  }

  /**
   * Loads one project's tasks from a clean query — first page, all statuses. The
   * panel remounts on every tab open (the tab strip is lazy), so this both
   * refreshes the roster and prevents a previous visit's rows from lingering
   * under a different project.
   */
  function loadForProject(projectId: string) {
    query.value = { ...emptyQuery(), projectIds: [projectId] }
    items.value = []
    return load()
  }

  /**
   * Loads one campaign's tasks from a clean query — the twin of `loadForProject`,
   * filtering `campaignIds` instead of `projectIds`. Rebuilding the query from
   * `emptyQuery()` rather than mutating it is what stops the previous owner's
   * filter surviving a switch between an owner kind and another.
   */
  function loadForCampaign(campaignId: string) {
    query.value = { ...emptyQuery(), campaignIds: [campaignId] }
    items.value = []
    return load()
  }

  /**
   * Loads one contact's tasks from a clean query — the third of the owner
   * loaders. Rebuilt from `emptyQuery()` like its siblings, which is what stops
   * a previous owner's filter surviving the switch.
   */
  function loadForContact(contactId: string) {
    query.value = { ...emptyQuery(), contactIds: [contactId] }
    items.value = []
    return load()
  }

  /**
   * Loads one partner's tasks from a clean query — the last of the four owner
   * loaders. Rebuilt from `emptyQuery()` like its siblings.
   */
  function loadForPartner(partnerId: string) {
    query.value = { ...emptyQuery(), partnerIds: [partnerId] }
    items.value = []
    return load()
  }

  /**
   * Narrows to one status, or clears the restriction when given nothing. Always
   * returns to the first page.
   */
  function setStatusFilter(status?: string) {
    query.value.status = status || undefined
    query.value.pageNumber = 1
    return load()
  }

  /** Moves within the current result set. Filters are untouched. */
  function setPage({ page }: { page: number }) {
    // The paginator is zero-based; the API is one-based. Page size is fixed, so
    // the event's `rows` is NOT read — that omission is what makes an arbitrary
    // page size unreachable from the UI.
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
    pageSize: PAGE_SIZE,
    loadForProject,
    loadForCampaign,
    loadForContact,
    loadForPartner,
    setStatusFilter,
    setPage,
  }
})
