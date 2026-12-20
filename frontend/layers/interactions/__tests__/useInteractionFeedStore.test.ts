import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { useInteractionFeedStore, MAX_FEED_DEPTH } from '~~/layers/interactions/stores/useInteractionFeedStore'

const FEED = '/api/interactions'
const ACTIONS = '/api/interactions/actions'

function page(overrides: Record<string, unknown> = {}) {
  return { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0, ...overrides }
}

const CATALOGUE = [
  { action: 'Approved', entityTypes: ['Partners', 'Projects'] },
  { action: 'Blocked', entityTypes: ['Tasks'] },
  { action: 'Created', entityTypes: ['Partners', 'Contacts'] },
]

function lastParams(): Record<string, unknown> {
  return getMock.mock.calls.filter((c) => c[0] === FEED).at(-1)![1] as Record<string, unknown>
}

function feedCalls() {
  return getMock.mock.calls.filter((c) => c[0] === FEED)
}

describe('useInteractionFeedStore', () => {
  beforeEach(() => {
    setActivePinia(createPinia())
    getMock.mockReset()
    // The feed stub ECHOES the requested page, as the server does. A stub that
    // always answered `page: 1` would make every assertion about where the store
    // ended up pass or fail for the stub's reasons rather than the store's — the
    // store adopts what the response reports, which is the correct behaviour and
    // is what makes the echo the honest fixture.
    getMock.mockImplementation((route: string, params?: Record<string, unknown>) =>
      route === ACTIONS
        ? Promise.resolve(CATALOGUE)
        : Promise.resolve(page({
            page: (params?.pageNumber as number) ?? 1,
            pageSize: (params?.pageSize as number) ?? 20,
          })))
  })

  // ── buildParams ───────────────────────────────────────────────────────────

  it('sends only paging when nothing is filtered', async () => {
    const store = useInteractionFeedStore()
    await store.fetch()

    expect(lastParams()).toEqual({ pageNumber: 1, pageSize: 20 })
  })

  it('repeats entityTypes as an array', async () => {
    const store = useInteractionFeedStore()
    store.entityTypes = ['Partners', 'Tasks']
    await store.applyFilters()

    expect(lastParams().entityTypes).toEqual(['Partners', 'Tasks'])
  })

  it('omits an empty entity-type selection rather than sending an empty array', async () => {
    const store = useInteractionFeedStore()
    store.entityTypes = []
    await store.applyFilters()

    expect(lastParams()).not.toHaveProperty('entityTypes')
  })

  it('sends the actor and the action when set', async () => {
    const store = useInteractionFeedStore()
    store.actorUserId = 'user-1'
    store.action = 'ProfileUpdated'
    await store.applyFilters()

    expect(lastParams().actorUserId).toBe('user-1')
    expect(lastParams().action).toBe('ProfileUpdated')
  })

  /**
   * The trap this store exists to avoid. The picker hands back local midnight and
   * the endpoint binds an instant, not a date — so sending midnight for `to`
   * would silently drop everything recorded after 00:00 on the reader's last
   * chosen day, with a 200.
   *
   * Asserted on the LOCAL parts rather than the ISO string: the string is UTC and
   * would differ per machine, while the property under test is "the whole of the
   * reader's day", which is local by definition.
   */
  it('widens a picked day into the whole local day', async () => {
    const store = useInteractionFeedStore()
    const day = new Date(2026, 7, 10, 15, 42) // 10 Aug 2026, mid-afternoon local
    store.from = day
    store.to = day
    await store.applyFilters()

    const from = new Date(lastParams().from as string)
    const to = new Date(lastParams().to as string)

    expect(from.getFullYear()).toBe(2026)
    expect(from.getMonth()).toBe(7)
    expect(from.getDate()).toBe(10)
    expect(from.getHours()).toBe(0)
    expect(from.getMinutes()).toBe(0)

    expect(to.getDate()).toBe(10)
    expect(to.getHours()).toBe(23)
    expect(to.getMinutes()).toBe(59)

    // The same day in both is a usable one-day query, not an empty one.
    expect(to.getTime()).toBeGreaterThan(from.getTime())
  })

  // ── Paging ────────────────────────────────────────────────────────────────

  it('returns to the first page whenever a filter is applied', async () => {
    const store = useInteractionFeedStore()

    await store.setPage({ pageNumber: 4, pageSize: 20 })
    expect(store.pageNumber).toBe(4)

    store.action = 'Created'
    await store.applyFilters()

    expect(lastParams().pageNumber).toBe(1)
  })

  it('returns to the first page when filters are reset', async () => {
    const store = useInteractionFeedStore()
    store.entityTypes = ['Tasks']
    store.actorUserId = 'user-1'
    store.from = new Date(2026, 0, 1)
    store.action = 'Blocked'

    await store.resetFilters()

    expect(store.hasActiveFilters).toBe(false)
    expect(lastParams()).toEqual({ pageNumber: 1, pageSize: 20 })
  })

  /**
   * The server refuses past a depth ceiling because the feed is merged from five
   * logs. A control that offered the page anyway would turn a designed limit into
   * a toast.
   */
  it('clamps paging to the depth the server serves', async () => {
    const store = useInteractionFeedStore()

    expect(store.maxPageNumber).toBe(MAX_FEED_DEPTH / 20)

    await store.setPage({ pageNumber: 999, pageSize: 20 })

    expect(store.pageNumber).toBe(MAX_FEED_DEPTH / 20)
    expect(lastParams().pageNumber).toBe(MAX_FEED_DEPTH / 20)
  })

  it('reports how far the reader may reach when the feed is deeper than the ceiling', async () => {
    const store = useInteractionFeedStore()
    getMock.mockImplementation((route: string) =>
      route === ACTIONS
        ? Promise.resolve(CATALOGUE)
        : Promise.resolve(page({ totalCount: 5000, totalPages: 250, pageSize: 20 })))

    await store.fetch()

    expect(store.truncatedByDepth).toBe(true)
    expect(store.reachableCount).toBe(MAX_FEED_DEPTH)
  })

  it('reports the whole total when the feed fits inside the ceiling', async () => {
    const store = useInteractionFeedStore()
    getMock.mockImplementation((route: string) =>
      route === ACTIONS
        ? Promise.resolve(CATALOGUE)
        : Promise.resolve(page({ totalCount: 137, totalPages: 7, pageSize: 20 })))

    await store.fetch()

    expect(store.truncatedByDepth).toBe(false)
    expect(store.reachableCount).toBe(137)
  })

  // ── The action catalogue ──────────────────────────────────────────────────

  it('loads the action catalogue once', async () => {
    const store = useInteractionFeedStore()

    await store.fetchActionCatalogue()
    await store.fetchActionCatalogue()

    expect(getMock.mock.calls.filter((c) => c[0] === ACTIONS)).toHaveLength(1)
    expect(store.actionCatalogue).toHaveLength(3)
  })

  it('offers every action when no module is selected', async () => {
    const store = useInteractionFeedStore()
    await store.fetchActionCatalogue()

    expect(store.availableActions.map((a) => a.action)).toEqual(['Approved', 'Blocked', 'Created'])
  })

  /**
   * Offering `Blocked` to somebody filtering partners promises a result that
   * cannot exist, and the empty page that follows reads as "there is no blocked
   * partner activity" when the truth is "partners cannot be blocked".
   */
  it('narrows the offered actions to the selected modules', async () => {
    const store = useInteractionFeedStore()
    await store.fetchActionCatalogue()

    store.entityTypes = ['Partners']
    expect(store.availableActions.map((a) => a.action)).toEqual(['Approved', 'Created'])

    store.entityTypes = ['Tasks']
    expect(store.availableActions.map((a) => a.action)).toEqual(['Blocked'])
  })

  /**
   * The action control falls back to its placeholder once its value leaves the
   * options, so leaving the value set puts a filter on the wire that the control
   * says is off — and the popover badge counts it too. The empty feed is the
   * symptom; the screen contradicting itself is the defect.
   */
  it('drops an action the module selection has narrowed away', async () => {
    const store = useInteractionFeedStore()
    await store.fetchActionCatalogue()

    store.action = 'Approved'
    store.entityTypes = ['Partners']
    await store.applyFilters()

    // Partners record Approved, so nothing is pruned.
    expect(store.action).toBe('Approved')
    expect(lastParams().action).toBe('Approved')

    store.entityTypes = ['Tasks']
    await store.applyFilters()

    expect(store.action).toBeNull()
    expect(lastParams().action).toBeUndefined()
    expect(store.advancedFilterCount).toBe(0)
  })

  it('keeps an action the selection still records', async () => {
    const store = useInteractionFeedStore()
    await store.fetchActionCatalogue()

    store.action = 'Created'
    store.entityTypes = ['Partners', 'Contacts']
    await store.applyFilters()

    expect(store.action).toBe('Created')
    expect(lastParams().action).toBe('Created')
  })

  /**
   * The guard that keeps the prune from becoming a second bug. `availableActions`
   * is derived from the fetched catalogue, and `fetchActionCatalogue` swallows its
   * failure on purpose so the page survives without the filter — leaving the
   * catalogue empty, which narrows `availableActions` to nothing. Pruning on that
   * would read one network failure as "no action is valid" and wipe the reader's
   * filter.
   */
  it('keeps the action when the catalogue never loaded', async () => {
    const store = useInteractionFeedStore()
    getMock.mockImplementation((route: string, params?: Record<string, unknown>) =>
      route === ACTIONS
        ? Promise.reject(new Error('boom'))
        : Promise.resolve(page({ page: (params?.pageNumber as number) ?? 1 })))

    await store.fetchActionCatalogue()
    expect(store.actionCatalogueLoaded).toBe(false)
    expect(store.availableActions).toEqual([])

    store.action = 'Approved'
    store.entityTypes = ['Tasks']
    await store.applyFilters()

    expect(store.action).toBe('Approved')
    expect(lastParams().action).toBe('Approved')
  })

  it('keeps the feed readable when the catalogue fails to load', async () => {
    const store = useInteractionFeedStore()
    getMock.mockImplementation((route: string) =>
      route === ACTIONS ? Promise.reject(new Error('boom')) : Promise.resolve(page()))

    await store.fetchActionCatalogue()
    await store.fetch()

    expect(store.actionCatalogue).toEqual([])
    expect(store.actionCatalogueLoaded).toBe(false)
    expect(store.error).toBeNull()
    expect(feedCalls()).toHaveLength(1)
  })

  // ── Failure ───────────────────────────────────────────────────────────────

  it('keeps what is on screen when a page fails to load', async () => {
    const store = useInteractionFeedStore()
    getMock.mockImplementation((route: string) =>
      route === ACTIONS
        ? Promise.resolve(CATALOGUE)
        : Promise.resolve(page({ items: [{ id: 'a' }], totalCount: 1, pageSize: 20 })))
    await store.fetch()

    getMock.mockImplementation(() => Promise.reject(new Error('nope')))
    await store.setPage({ pageNumber: 2, pageSize: 20 })

    expect(store.items).toHaveLength(1)
    expect(store.error).toBe('nope')
  })

  // ── loadMore (the phone list) ─────────────────────────────────────────────

  it('appends the next page under the entries already read, filters intact', async () => {
    getMock.mockImplementation((route: string, params?: Record<string, unknown>) =>
      route === ACTIONS
        ? Promise.resolve(CATALOGUE)
        : Promise.resolve(page({
            items: [{ id: `e${params?.pageNumber}` }],
            page: params?.pageNumber as number,
            pageSize: 20,
            totalCount: 60,
            totalPages: 3,
          })))
    const store = useInteractionFeedStore()
    store.actorUserId = 'u1'
    await store.applyFilters()

    await store.loadMore()

    expect(store.items.map((e) => e.id)).toEqual(['e1', 'e2'])
    expect(store.pageNumber).toBe(2)
    expect(lastParams()).toMatchObject({ pageNumber: 2, actorUserId: 'u1' })
  })

  it('has no more to load on the last page', async () => {
    getMock.mockResolvedValue(page({ page: 1, totalCount: 5, totalPages: 1 }))
    const store = useInteractionFeedStore()
    await store.fetch()

    expect(store.hasMore).toBe(false)
    await store.loadMore()
    expect(feedCalls()).toHaveLength(1)
  })

  /** The depth ceiling holds for appending too: the server refuses past it. */
  it('stops at the depth the server serves', async () => {
    getMock.mockResolvedValue(page({ page: MAX_FEED_DEPTH / 20, pageSize: 20, totalCount: 5000, totalPages: 250 }))
    const store = useInteractionFeedStore()
    await store.fetch()

    expect(store.hasMore).toBe(false)
  })

  it('keeps the entries on screen when the next page fails', async () => {
    getMock.mockResolvedValueOnce(page({ items: [{ id: 'e1' }], page: 1, totalCount: 40, totalPages: 2 }))
    const store = useInteractionFeedStore()
    await store.fetch()
    getMock.mockRejectedValueOnce(new Error('boom'))

    await store.loadMore()

    expect(store.items.map((e) => e.id)).toEqual(['e1'])
    expect(store.pageNumber).toBe(1)
    expect(store.loadingMore).toBe(false)
  })
})
