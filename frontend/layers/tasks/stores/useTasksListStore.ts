import { TASK_ROUTES } from '../constants/task-routes'
import type { TaskListItem, TaskPage, TaskStatistics } from '../types/task'

/**
 * Owns the tasks list + paging + filter state, mirroring `useProjectsListStore` /
 * `useCampaignsListStore`: filter refs that components `v-model`, and a store
 * that never fetches on mutation by itself — a component changes a ref, then
 * calls `applyFilters()`. One user action → one request.
 *
 * SCOPE is what makes this list different from every other one in the app. Tasks
 * open on the caller's OWN queue rather than organisation-wide, because that is
 * the reason to open the screen. It is modelled as a filter, not a second page:
 * `'mine'` sends the caller's local user id as the sole `assigneeUserIds` entry,
 * `'all'` omits the parameter.
 *
 * Following the `includeArchived` precedent in `useCampaignsListStore`, "active"
 * means DIFFERS FROM THE DEFAULT — so `scope === 'all'` counts as an active
 * filter and `resetFilters()` returns the caller to `'mine'`. Reset brings you
 * back to your own queue rather than widening away from it.
 *
 * Enum filters (`status`, `priority`) are sent by NAME and MUST be omitted when
 * empty — the endpoint 400s on an unparseable enum rather than ignoring it.
 */

/** Whose tasks the list shows. `'mine'` is the default. */
export type TaskScope = 'mine' | 'all'

/**
 * The Status control's default: Pending or In progress — the work still to do.
 * Not an enum member, so it NEVER goes over the wire as `status` (the endpoint
 * 400s on an unparseable enum); it is sent as `liveOnly=true` instead. `null`
 * (the control cleared) is every status.
 */
export const OPEN_STATUS = 'Open'

/**
 * A stats-strip tile. Each names the figure it counts, and `applyStat` sets the
 * list to the filter that selects exactly those rows.
 */
export type TaskStatKey = 'all' | 'blocked' | 'overdue' | 'Pending' | 'InProgress'

export const useTasksListStore = defineStore('tasksList', () => {
  const items = ref<TaskListItem[]>([])
  const loading = ref(false)
  const error = ref<string | null>(null)
  const pageNumber = ref(1)
  const pageSize = ref(20)
  const totalCount = ref(0)
  const totalPages = ref(0)

  // ── Statistics state ──────────────────────────────────────────────────────
  // The strip's board figures. They share this store's lifecycle and NOTHING
  // ELSE: the endpoint takes no parameters, so neither the filters below nor
  // `scope` can move them — the figures are organisation-wide even when the list
  // is showing only the caller's queue, which is why the page states that.
  //
  // `null` until the first successful load, never after — a failure keeps the
  // last known figures, because a fabricated 0 is indistinguishable from a real
  // one on the very tile a reader checks to ask whether anything is overdue.
  const statistics = ref<TaskStatistics | null>(null)
  const statisticsLoading = ref(false)
  const statisticsError = ref<string | null>(null)

  // ── Filter state ────────────────────────────────────────────────────────────
  const scope = ref<TaskScope>('mine')
  const search = ref('')
  const status = ref<string | null>(OPEN_STATUS)
  const priority = ref<string | null>(null)
  const taskTypeIds = ref<string[]>([])
  const tagIds = ref<string[]>([])
  // Tri-state: `undefined` means "either" and is the only value that omits the
  // parameter. `false` is a real query ("only unblocked"), not an unset filter.
  const blocked = ref<boolean | undefined>(undefined)
  const overdueOnly = ref(false)
  const dueFrom = ref<string | null>(null)
  const dueTo = ref<string | null>(null)

  /**
   * Any filter currently narrowing the list — i.e. anything differing from its
   * default. `scope` is included precisely because its default is `'mine'`:
   * widening to `'all'` IS a deviation, and reset must undo it.
   */
  const hasActiveFilters = computed(() =>
    scope.value !== 'mine'
    || search.value.trim() !== ''
    || status.value !== OPEN_STATUS
    || priority.value != null
    || taskTypeIds.value.length > 0
    || tagIds.value.length > 0
    || blocked.value !== undefined
    || overdueOnly.value
    || dueFrom.value != null
    || dueTo.value != null,
  )

  /**
   * The tile whose filter is EXACTLY in force, else null. The figures count the
   * whole organisation over every status, so a tile needs `scope: 'all'` and no
   * other narrowing — one extra filter and the row count no longer matches it.
   */
  const activeStat = computed<TaskStatKey | null>(() => {
    const narrowed = search.value.trim() !== '' || priority.value != null
      || taskTypeIds.value.length > 0 || tagIds.value.length > 0
      || dueFrom.value != null || dueTo.value != null
    if (scope.value !== 'all' || narrowed) return null
    const either = blocked.value === undefined
    const plain = either && !overdueOnly.value
    if (status.value === null) {
      if (plain) return 'all'
      if (blocked.value === true && !overdueOnly.value) return 'blocked'
      if (either && overdueOnly.value) return 'overdue'
      return null
    }
    if ((status.value === 'Pending' || status.value === 'InProgress') && plain) return status.value
    return null
  })

  function buildParams(): Record<string, unknown> {
    const params: Record<string, unknown> = {
      pageNumber: pageNumber.value,
      pageSize: pageSize.value,
    }

    // Scope → assigneeUserIds. A null local id (account not mirrored) cannot
    // build the filter, so the list loads unscoped rather than sending `[null]`.
    // The page hides the scope control in that case, so the two agree.
    if (scope.value === 'mine') {
      const myId = useMyAccess().id.value
      if (myId) params.assigneeUserIds = [myId]
    }

    const term = search.value.trim()
    if (term) params.search = term
    // Enum by name; never blank (endpoint 400s on unparseable).
    if (status.value === OPEN_STATUS) params.liveOnly = true
    else if (status.value != null) params.status = status.value
    if (priority.value != null) params.priority = priority.value
    // Arrays → repeat-key form (ofetch emits this for arrays already).
    if (taskTypeIds.value.length) params.taskTypeIds = taskTypeIds.value
    if (tagIds.value.length) params.tagIds = tagIds.value
    // Tri-state: only `undefined` omits. `false` goes over the wire.
    if (blocked.value !== undefined) params.blocked = blocked.value
    // "Only" in the name: the off position is the absence of the parameter.
    if (overdueOnly.value) params.overdueOnly = true
    if (dueFrom.value != null) params.dueFrom = dueFrom.value
    if (dueTo.value != null) params.dueTo = dueTo.value
    return params
  }

  async function fetch() {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const page = await api.get<TaskPage>(TASK_ROUTES.list, buildParams())
      items.value = page.items
      pageNumber.value = page.page
      pageSize.value = page.pageSize
      totalCount.value = page.totalCount
      totalPages.value = page.totalPages
    }
    catch (e) {
      // useApi already surfaces a toast; keep whatever we hold so a failed page
      // change doesn't wipe the list the user is reading.
      error.value = e instanceof Error ? e.message : 'Failed to load tasks'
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

    // Scope is a filter like any other here, and the only one with a non-empty
    // default — a link that says `scope=all` is asking to widen past the queue.
    if (query.scope === 'mine' || query.scope === 'all') scope.value = query.scope
    if (one(query.search)) search.value = String(query.search)
    if (one(query.status)) status.value = String(query.status)
    if (one(query.priority)) priority.value = String(query.priority)
    if (query.taskTypeIds) taskTypeIds.value = many(query.taskTypeIds)
    if (query.tagIds) tagIds.value = many(query.tagIds)
    if (query.blocked === 'true') blocked.value = true
    if (query.blocked === 'false') blocked.value = false
    if (query.overdueOnly === 'true') overdueOnly.value = true
    if (one(query.dueFrom)) dueFrom.value = String(query.dueFrom)
    if (one(query.dueTo)) dueTo.value = String(query.dueTo)
  }

  /**
   * Load the board figures. Called on page mount and NOWHERE ELSE — not from
   * `fetch`, `applyFilters`, `setPage`, `resetFilters`, or a scope change.
   *
   * NO PARAMS ARGUMENT: the endpoint reads none, and it IGNORES unknown keys
   * rather than rejecting them, so a client that forwarded this store's fifteen
   * filters would keep getting 200s with unchanged figures — silently wrong.
   * `scope` in particular does NOT narrow these numbers.
   *
   * NO CACHE, and here that is correctness rather than hygiene: `overdue` is
   * computed against the SERVER'S CLOCK, so a cached response is not a
   * stale-but-true figure, it is a claim about the present computed in the past.
   */
  async function fetchStatistics() {
    statisticsLoading.value = true
    statisticsError.value = null
    try {
      const api = useApi()
      statistics.value = await api.get<TaskStatistics>(TASK_ROUTES.statistics)
    }
    catch (e) {
      // useApi already toasted; hold the message and keep what is on screen.
      statisticsError.value = e instanceof Error ? e.message : 'Failed to load task statistics'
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

  /** Apply the current filter state, landing back on page 1. */
  function applyFilters() {
    pageNumber.value = 1
    return fetch()
  }

  /** Every filter but scope and status back to empty. */
  function clearNarrowing() {
    search.value = ''
    priority.value = null
    taskTypeIds.value = []
    tagIds.value = []
    blocked.value = undefined
    overdueOnly.value = false
    dueFrom.value = null
    dueTo.value = null
  }

  /** Return every filter to its DEFAULT — scope back to `'mine'` — then reload. */
  function resetFilters() {
    scope.value = 'mine'
    status.value = OPEN_STATUS
    clearNarrowing()
    return applyFilters()
  }

  /**
   * A tile was clicked: list what its figure counts. The tile already in force
   * toggles off, back to the defaults.
   */
  function applyStat(key: TaskStatKey) {
    if (activeStat.value === key) return resetFilters()
    scope.value = 'all'
    clearNarrowing()
    status.value = key === 'Pending' || key === 'InProgress' ? key : null
    if (key === 'blocked') blocked.value = true
    if (key === 'overdue') overdueOnly.value = true
    return applyFilters()
  }

  return {
    items, loading, error, pageNumber, pageSize, totalCount, totalPages,
    statistics, statisticsLoading, statisticsError,
    scope, search, status, priority, taskTypeIds, tagIds, blocked, overdueOnly, dueFrom, dueTo,
    hasActiveFilters, activeStat,
    fetch, fetchStatistics, setPage, applyFilters, resetFilters, applyStat, hydrateFromQuery,
  }
})
