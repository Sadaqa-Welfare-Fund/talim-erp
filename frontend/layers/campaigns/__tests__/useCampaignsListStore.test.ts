import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { useCampaignsListStore } from '~~/layers/campaigns/stores/useCampaignsListStore'

const ROUTE = '/api/campaigns'
const STATS_ROUTE = '/api/campaigns/statistics'

function page(overrides: Record<string, unknown> = {}) {
  return { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0, ...overrides }
}

/**
 * The breakdown as the API sends it: all five statuses, SmartEnum order, zeros
 * included, `total` counting Archived — 3 + 0 + 12 + 0 + 27.
 */
function statistics() {
  return {
    total: 42,
    byStatus: [
      { id: 'Draft', name: 'Draft', count: 3 },
      { id: 'Planned', name: 'Planned', count: 0 },
      { id: 'Active', name: 'Active', count: 12 },
      { id: 'Completed', name: 'Completed', count: 0 },
      { id: 'Archived', name: 'Archived', count: 27 },
    ],
  }
}

function lastParams(): Record<string, unknown> {
  return getMock.mock.calls.at(-1)![1] as Record<string, unknown>
}

/** Every call to the statistics route, whatever else the store fetched. */
function statsCalls(): unknown[][] {
  return getMock.mock.calls.filter((call) => call[0] === STATS_ROUTE)
}

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  // One mock serves both endpoints, dispatched by URL — the store issues them
  // independently and a test must be able to tell which one it is looking at.
  getMock.mockImplementation((url: string) =>
    Promise.resolve(url === STATS_ROUTE ? statistics() : page()),
  )
})

describe('useCampaignsListStore param building', () => {
  it('sends only pagination when no filter is set', async () => {
    const store = useCampaignsListStore()

    await store.fetch()

    expect(getMock).toHaveBeenCalledWith(ROUTE, { pageNumber: 1, pageSize: 20 })
  })

  it('strips empty search, null status, empty type ids, null dates', async () => {
    const store = useCampaignsListStore()
    store.search = '   '
    store.status = null
    store.campaignTypeIds = []

    await store.fetch()

    const params = lastParams()
    expect(params).not.toHaveProperty('search')
    expect(params).not.toHaveProperty('status')
    expect(params).not.toHaveProperty('campaignTypeIds')
    expect(params).not.toHaveProperty('from')
    expect(params).not.toHaveProperty('to')
  })

  it('sends status as the enum name and type ids as an array', async () => {
    const store = useCampaignsListStore()
    store.status = 'Active'
    store.campaignTypeIds = ['t1', 't2']

    await store.fetch()

    expect(lastParams()).toMatchObject({ status: 'Active', campaignTypeIds: ['t1', 't2'] })
  })

  it('sends from/to ISO strings when set', async () => {
    const store = useCampaignsListStore()
    store.from = '2026-01-01T00:00:00.000Z'
    store.to = '2026-12-31T00:00:00.000Z'

    await store.fetch()

    expect(lastParams()).toMatchObject({
      from: '2026-01-01T00:00:00.000Z',
      to: '2026-12-31T00:00:00.000Z',
    })
  })

  it('sends includeArchived only when true', async () => {
    const store = useCampaignsListStore()

    await store.fetch()
    expect(lastParams()).not.toHaveProperty('includeArchived')

    store.includeArchived = true
    await store.fetch()
    expect(lastParams().includeArchived).toBe(true)
  })
})

describe('useCampaignsListStore filter application', () => {
  it('resets to page 1 on applyFilters', async () => {
    getMock.mockResolvedValue(page({ page: 3, totalCount: 100, totalPages: 5 }))
    const store = useCampaignsListStore()
    await store.setPage({ pageNumber: 3, pageSize: 20 })
    expect(store.pageNumber).toBe(3)

    getMock.mockResolvedValue(page({ page: 1 }))
    store.status = 'Active'
    await store.applyFilters()

    expect(lastParams().pageNumber).toBe(1)
  })

  it('setPage moves page without dropping active filters', async () => {
    const store = useCampaignsListStore()
    store.status = 'Active'
    store.campaignTypeIds = ['t1']

    await store.setPage({ pageNumber: 2, pageSize: 50 })

    expect(lastParams()).toMatchObject({
      pageNumber: 2,
      pageSize: 50,
      status: 'Active',
      campaignTypeIds: ['t1'],
    })
  })
})

describe('useCampaignsListStore.resetFilters', () => {
  it('clears every filter and reloads page 1', async () => {
    const store = useCampaignsListStore()
    store.search = 'x'
    store.status = 'Active'
    store.campaignTypeIds = ['t1']
    store.from = '2026-01-01T00:00:00.000Z'
    store.to = '2026-12-31T00:00:00.000Z'
    store.includeArchived = true
    expect(store.hasActiveFilters).toBe(true)

    await store.resetFilters()

    expect(store.hasActiveFilters).toBe(false)
    expect(getMock).toHaveBeenLastCalledWith(ROUTE, { pageNumber: 1, pageSize: 20 })
  })
})

describe('useCampaignsListStore.hasActiveFilters', () => {
  it('is true when includeArchived is on, false when nothing is set', () => {
    const store = useCampaignsListStore()
    expect(store.hasActiveFilters).toBe(false)

    store.includeArchived = true
    expect(store.hasActiveFilters).toBe(true)
  })

  it('treats a whitespace-only search as inactive', () => {
    const store = useCampaignsListStore()
    store.search = '   '
    expect(store.hasActiveFilters).toBe(false)
  })
})

describe('useCampaignsListStore.fetch failure', () => {
  it('records an error and leaves the list empty without throwing', async () => {
    getMock.mockRejectedValue(new Error('boom'))
    const store = useCampaignsListStore()

    await store.fetch()

    expect(store.items).toEqual([])
    expect(store.error).toBeTruthy()
    expect(store.loading).toBe(false)
  })
})

describe('useCampaignsListStore.fetchStatistics', () => {
  it('requests the statistics route with NO params argument', async () => {
    const store = useCampaignsListStore()

    await store.fetchStatistics()

    // Exactly one argument. The endpoint reads no query at all, and since it now
    // IGNORES unknown keys instead of rejecting them, a client that started
    // sending filters would keep returning 200 with unchanged numbers — silently
    // wrong rather than loudly broken. This is the assertion that catches it.
    expect(getMock).toHaveBeenCalledWith(STATS_ROUTE)
    expect(statsCalls()).toEqual([[STATS_ROUTE]])
  })

  it('sends no params even with every filter set', async () => {
    const store = useCampaignsListStore()
    store.search = 'winter'
    store.status = 'Active'
    store.campaignTypeIds = ['t1', 't2']
    store.from = '2026-01-01T00:00:00.000Z'
    store.to = '2026-12-31T00:00:00.000Z'
    store.includeArchived = true
    await store.setPage({ pageNumber: 3, pageSize: 50 })

    await store.fetchStatistics()

    expect(statsCalls()).toEqual([[STATS_ROUTE]])
  })

  it('stores the breakdown exactly as received', async () => {
    const store = useCampaignsListStore()

    await store.fetchStatistics()

    // Order preserved, zero buckets kept, nothing sorted or dropped client-side.
    expect(store.statistics).toEqual(statistics())
    expect(store.statistics!.byStatus.map((b) => b.id)).toEqual([
      'Draft', 'Planned', 'Active', 'Completed', 'Archived',
    ])
    expect(store.statistics!.byStatus.reduce((sum, b) => sum + b.count, 0)).toBe(
      store.statistics!.total,
    )
    expect(store.statisticsLoading).toBe(false)
    expect(store.statisticsError).toBeNull()
  })

  it('hits the network on every call — no cache, no params-key dedupe', async () => {
    const store = useCampaignsListStore()

    await store.fetchStatistics()
    await store.fetchStatistics()

    // With no parameters an identity guard would have a CONSTANT key and skip
    // every call after the first, freezing the tiles for the life of the store.
    expect(statsCalls()).toHaveLength(2)
  })

  it('keeps the previous breakdown when a refetch fails', async () => {
    const store = useCampaignsListStore()
    await store.fetch()
    await store.fetchStatistics()
    const loaded = store.statistics

    getMock.mockRejectedValueOnce(new Error('boom'))
    await store.fetchStatistics()

    expect(store.statistics).toEqual(loaded)
    expect(store.statisticsError).toBeTruthy()
    expect(store.statisticsLoading).toBe(false)
    // The two halves of the store do not knock each other over.
    expect(store.items).toEqual([])
    expect(store.totalCount).toBe(0)
    expect(store.error).toBeNull()
  })
})

describe('useCampaignsListStore statistics isolation', () => {
  it('is not refetched by list operations', async () => {
    const store = useCampaignsListStore()
    await store.fetchStatistics()

    store.search = 'winter'
    await store.applyFilters()
    await store.setPage({ pageNumber: 2, pageSize: 20 })
    await store.resetFilters()
    await store.fetch()

    // Filters, paging and the archived toggle cannot move numbers the endpoint
    // computes over the whole module.
    expect(statsCalls()).toHaveLength(1)
  })
})

/**
 * The phone list's Load more: the next page APPENDED under the rows already
 * read, with the filters still applied.
 */
describe('useCampaignsListStore.loadMore', () => {
  const row = (id: string) => ({ id, name: id })

  it('appends the next page, keeping the filters', async () => {
    const store = useCampaignsListStore()
    store.status = 'Active'
    getMock.mockResolvedValueOnce(page({ items: [row('a')], page: 1, totalCount: 2, totalPages: 2 }))
    await store.fetch()
    getMock.mockResolvedValueOnce(page({ items: [row('b')], page: 2, totalCount: 2, totalPages: 2 }))

    expect(store.hasMore).toBe(true)
    await store.loadMore()

    expect(store.items.map((c) => c.id)).toEqual(['a', 'b'])
    expect(store.pageNumber).toBe(2)
    expect(store.hasMore).toBe(false)
    expect(getMock).toHaveBeenLastCalledWith(ROUTE, expect.objectContaining({ pageNumber: 2, status: 'Active' }))
  })

  it('does nothing on the last page', async () => {
    const store = useCampaignsListStore()
    getMock.mockResolvedValueOnce(page({ items: [row('a')], page: 1, totalCount: 1, totalPages: 1 }))
    await store.fetch()
    getMock.mockClear()

    await store.loadMore()

    expect(getMock).not.toHaveBeenCalled()
  })

  it('keeps the rows and the page when it fails', async () => {
    const store = useCampaignsListStore()
    getMock.mockResolvedValueOnce(page({ items: [row('a')], page: 1, totalCount: 2, totalPages: 2 }))
    await store.fetch()
    getMock.mockRejectedValueOnce(new Error('boom'))

    await store.loadMore()

    expect(store.items.map((c) => c.id)).toEqual(['a'])
    expect(store.pageNumber).toBe(1)
    expect(store.loadingMore).toBe(false)
  })
})
