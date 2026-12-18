import { INTERACTION_ROUTES } from '../constants/interaction-routes'
import type {
  InteractionAction,
  InteractionEntityType,
  InteractionEntry,
  InteractionPage,
} from '../types/interaction'

/**
 * Owns the system-wide interaction feed at `/interactions` — filters, paging,
 * and the action vocabulary the action filter is built from.
 *
 * Mirrors `useNotesListStore`: filter refs a component `v-model`s, and a store
 * that never fetches on mutation by itself. A component changes a ref, then
 * calls `applyFilters()`. One user action → one request.
 *
 * READ-ONLY, and the only list store in this app that is entirely so. There is
 * nothing to write: the feed composes activity the modules already record.
 */

/**
 * The furthest into the feed the endpoint will go, in rows.
 *
 * MIRRORED FROM THE SERVER, which is the uncomfortable part and is stated rather
 * than hidden. The feed is merged from five logs, so assembling page P at size S
 * costs the top P×S rows from EACH of them; the server refuses past this with a
 * 400. Holding the number here lets the paginator stop offering pages the server
 * would reject, instead of letting a reader click into an error.
 *
 * The duplication is the lesser evil: the alternative is a control that offers
 * page 12 and turns it into a toast. If the server's ceiling moves, this moves —
 * and the failure if it is forgotten is a paginator that stops early, not one
 * that lies.
 */
export const MAX_FEED_DEPTH = 1000

export const useInteractionFeedStore = defineStore('interactionFeed', () => {
  const items = ref<InteractionEntry[]>([])
  const loading = ref(false)
  const error = ref<string | null>(null)
  const pageNumber = ref(1)
  /** Twenty, as the tables use. An entry is one dense line, not prose. */
  const pageSize = ref(20)
  const totalCount = ref(0)
  const totalPages = ref(0)

  // ── The action vocabulary ───────────────────────────────────────────────────
  // Loaded once per store lifetime and never refetched: the endpoint takes no
  // parameters, so none of the filters below can move it, and a second request
  // would return the same list. A code recorded for the first time while the
  // page is open appears on the next visit — which is the same freshness every
  // other catalogue in this app has.
  const actionCatalogue = ref<InteractionAction[]>([])
  const actionCatalogueLoaded = ref(false)

  // ── Filter state ────────────────────────────────────────────────────────────
  // No search: the endpoint has none. A box that filtered the loaded page would
  // narrow twenty of three hundred while looking like it narrowed all of them.
  const entityTypes = ref<InteractionEntityType[]>([])
  const actorUserId = ref<string | null>(null)
  const from = ref<Date | null>(null)
  const to = ref<Date | null>(null)
  const action = ref<string | null>(null)

  const hasActiveFilters = computed(() =>
    entityTypes.value.length > 0
    || actorUserId.value != null
    || from.value != null
    || to.value != null
    || action.value != null,
  )

  /** The advanced popover's badge — the visible row's filters are excluded, being visible. */
  const advancedFilterCount = computed(() => {
    let n = 0
    if (from.value) n++
    if (to.value) n++
    if (action.value) n++
    return n
  })

  /**
   * The actions worth offering for the current type selection.
   *
   * With no type filter, everything. With one, only the actions those types
   * record: offering `Blocked` to somebody filtering partners promises a result
   * that cannot exist, and an empty page reads as "there is no blocked partner
   * activity" when the truth is "partners cannot be blocked".
   */
  const availableActions = computed<InteractionAction[]>(() => {
    if (entityTypes.value.length === 0) return actionCatalogue.value
    const selected = new Set<InteractionEntityType>(entityTypes.value)
    return actionCatalogue.value.filter((a) => a.entityTypes.some((t) => selected.has(t)))
  })

  /** How deep the reader may page before the server refuses. At least one. */
  const maxPageNumber = computed(() => Math.max(1, Math.floor(MAX_FEED_DEPTH / pageSize.value)))

  /** True when the feed holds more than the reader can page to. */
  const truncatedByDepth = computed(() => totalPages.value > maxPageNumber.value)

  /**
   * The page the paginator may show — the feed's own total, capped at the depth
   * the server serves, so the control never offers a page that would 400.
   */
  const reachableCount = computed(() => Math.min(totalCount.value, maxPageNumber.value * pageSize.value))

  /**
   * The whole local day as an instant range.
   *
   * `DatePicker` hands back a `Date` at local midnight, and this endpoint binds
   * `DateTimeOffset` — not a date. Sending midnight for `to` would drop
   * everything recorded after 00:00 on the reader's last chosen day, quietly and
   * with a 200.
   *
   * NOT the `toIsoDate` the notes filters use, and the difference is the trap:
   * that endpoint binds a DATE and 400s on a time component, so there the fix is
   * to strip the time. Here the fix is to widen it. Same-looking control, same
   * class of bug, opposite correction — which is why neither should be copied
   * from the other without reading the endpoint.
   *
   * `toISOString()` is what converts to UTC, and doing it on a value already
   * pushed to the day's edges is correct: the edges are the reader's local ones.
   */
  function startOfDay(d: Date): string {
    const start = new Date(d)
    start.setHours(0, 0, 0, 0)
    return start.toISOString()
  }

  function endOfDay(d: Date): string {
    const end = new Date(d)
    end.setHours(23, 59, 59, 999)
    return end.toISOString()
  }

  function buildParams(): Record<string, unknown> {
    const params: Record<string, unknown> = {
      pageNumber: pageNumber.value,
      pageSize: pageSize.value,
    }

    // Repeated per value on the wire — the endpoint reads `?entityTypes=a&entityTypes=b`.
    if (entityTypes.value.length > 0) params.entityTypes = [...entityTypes.value]
    if (actorUserId.value) params.actorUserId = actorUserId.value
    if (from.value) params.from = startOfDay(from.value)
    if (to.value) params.to = endOfDay(to.value)
    if (action.value) params.action = action.value

    return params
  }

  async function fetch() {
    loading.value = true
    error.value = null
    try {
      const api = useApi()
      const page = await api.get<InteractionPage>(INTERACTION_ROUTES.feed, buildParams())
      items.value = page.items
      pageNumber.value = page.page
      pageSize.value = page.pageSize
      totalCount.value = page.totalCount
      totalPages.value = page.totalPages
    }
    catch (e) {
      // useApi already surfaced a toast; keep what is on screen so a failed page
      // change does not wipe the stream the reader was reading.
      error.value = e instanceof Error ? e.message : 'Failed to load the interaction feed'
    }
    finally {
      loading.value = false
    }
  }

  /**
   * Load the action vocabulary. Called on page mount and nowhere else.
   *
   * Guarded rather than deduped: the guard is what makes a second mount within
   * one session free, and there is nothing the filters can do to invalidate it.
   */
  async function fetchActionCatalogue() {
    if (actionCatalogueLoaded.value) return
    try {
      const api = useApi()
      actionCatalogue.value = await api.get<InteractionAction[]>(INTERACTION_ROUTES.actions)
      actionCatalogueLoaded.value = true
    }
    catch {
      // Already toasted. The filter renders with no options rather than the page
      // failing: a reader who cannot filter by action can still read the feed,
      // and the other three filters are unaffected.
    }
  }

  /**
   * The phone list's Load more: the next page APPENDED under the entries already
   * read, filters intact. Its own `loadingMore`, because `loading` dims the feed,
   * which appending must not do. Stops at the depth ceiling like the pager. A
   * failure keeps the entries and the page number (useApi has toasted), so the
   * button can try again.
   */
  const loadingMore = ref(false)
  const hasMore = computed(() => pageNumber.value < Math.min(totalPages.value, maxPageNumber.value))

  async function loadMore() {
    if (!hasMore.value || loadingMore.value) return
    loadingMore.value = true
    try {
      const api = useApi()
      const next = await api.get<InteractionPage>(INTERACTION_ROUTES.feed, {
        ...buildParams(),
        pageNumber: pageNumber.value + 1,
      })
      items.value = [...items.value, ...next.items]
      pageNumber.value = next.page
      totalCount.value = next.totalCount
      totalPages.value = next.totalPages
    }
    catch {
      // Already toasted; the entries on screen stay.
    }
    finally {
      loadingMore.value = false
    }
  }

  /** Move to a page without touching filters. Clamped to what the server serves. */
  function setPage(next: { pageNumber: number, pageSize: number }) {
    pageSize.value = next.pageSize
    pageNumber.value = Math.min(next.pageNumber, maxPageNumber.value)
    return fetch()
  }

  /** Apply the current filter state, landing back on page one. */
  function applyFilters() {
    pruneUnavailableAction()

    // The page the reader was on described a set that no longer exists.
    pageNumber.value = 1
    return fetch()
  }

  /**
   * Drop the action filter when the module selection has narrowed it out of
   * existence.
   *
   * <strong>The empty feed is the symptom; the lie is the defect.</strong>
   * `availableActions` narrows with the types, and a `Select` whose value is no
   * longer among its options falls back to the placeholder — so the control
   * states the filter is off while `buildParams` keeps putting it on the wire,
   * and `advancedFilterCount` keeps counting it on the popover's badge. Picking
   * `Approved` and then narrowing to Tasks leaves a reader looking at an empty
   * feed, a blank action control and a badge reading one.
   *
   * <strong>Cleared rather than restored later.</strong> Widening the types again
   * does not bring it back, deliberately: quietly re-arming a filter the reader
   * last saw as blank would be the same lie with the sign flipped.
   *
   * <strong>Guarded on the catalogue having loaded, and that guard is not
   * defensive padding.</strong> `availableActions` is derived from a fetched
   * list, and `fetchActionCatalogue` swallows its failure on purpose so the page
   * survives without the filter. An unloaded or failed catalogue is empty, which
   * narrows `availableActions` to nothing and would read as "no action is valid"
   * — turning one network failure into a filter silently wiped out from under
   * the reader.
   */
  function pruneUnavailableAction() {
    if (!actionCatalogueLoaded.value || action.value == null) return

    if (!availableActions.value.some((a) => a.action === action.value)) {
      action.value = null
    }
  }

  /** Return every filter to its default, then reload. */
  function resetFilters() {
    entityTypes.value = []
    actorUserId.value = null
    from.value = null
    to.value = null
    action.value = null
    return applyFilters()
  }

  return {
    items,
    loading,
    error,
    pageNumber,
    pageSize,
    totalCount,
    totalPages,
    actionCatalogue,
    actionCatalogueLoaded,
    entityTypes,
    actorUserId,
    from,
    to,
    action,
    hasActiveFilters,
    advancedFilterCount,
    availableActions,
    maxPageNumber,
    truncatedByDepth,
    reachableCount,
    buildParams,
    fetch,
    fetchActionCatalogue,
    setPage,
    loadingMore,
    hasMore,
    loadMore,
    applyFilters,
    resetFilters,
  }
})
