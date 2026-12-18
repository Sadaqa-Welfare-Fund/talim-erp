import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { useProjectsListStore } from '~~/layers/projects/stores/useProjectsListStore'

const ROUTE = '/api/projects'
const STATS_ROUTE = '/api/projects/statistics'

function page(overrides: Record<string, unknown> = {}) {
  return { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0, ...overrides }
}

/**
 * Two counters, two SUMS in other units, four partitions, no tally. The sums are
 * the point: 45000 people and 8200 deliverable units beside 120 projects.
 */
function statistics() {
  return {
    total: 120,
    paused: 8,
    delayed: 11,
    beneficiaries: 45000,
    targetQuantity: 8200,
    byStatus: [
      { id: 'Draft', name: 'Draft', count: 20 },
      { id: 'Proposal', name: 'Proposal', count: 12 },
      { id: 'Planned', name: 'Planned', count: 18 },
      { id: 'InProgress', name: 'In Progress', count: 55 },
      { id: 'Completed', name: 'Completed', count: 10 },
      { id: 'Rejected', name: 'Rejected', count: 0 },
      { id: 'Cancelled', name: 'Cancelled', count: 5 },
    ],
    byPriority: [
      { id: 'Low', name: 'Low', count: 30 },
      { id: 'Medium', name: 'Medium', count: 45 },
      { id: 'High', name: 'High', count: 40 },
      { id: 'Urgent', name: 'Urgent', count: 5 },
    ],
    byType: [
      { id: 't-relief', name: 'Relief', count: 70 },
      { id: 't-wash', name: 'WASH', count: 50 },
    ],
    byCountry: [
      { id: 'c-ke', name: 'Kenya', count: 80 },
      { id: 'c-sd', name: 'Sudan', count: 40 },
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
  // One mock, two endpoints — dispatched by URL so a test can tell them apart.
  getMock.mockImplementation((url: string) =>
    Promise.resolve(url === STATS_ROUTE ? statistics() : page()),
  )
})

describe('useProjectsListStore param building', () => {
  it('sends only pagination when no filter is set', async () => {
    const store = useProjectsListStore()
    await store.fetch()
    expect(getMock).toHaveBeenCalledWith(ROUTE, { pageNumber: 1, pageSize: 20 })
  })

  it('strips empties: never a blank enum, empty arrays, or null dates', async () => {
    const store = useProjectsListStore()
    store.search = '   '
    store.status = null
    store.priority = null
    store.projectTypeIds = []
    store.countryIds = []

    await store.fetch()

    const p = lastParams()
    for (const k of ['search', 'status', 'priority', 'projectTypeIds', 'countryIds', 'from', 'to']) {
      expect(p).not.toHaveProperty(k)
    }
  })

  it('sends status/priority as enum names and type/country as arrays', async () => {
    const store = useProjectsListStore()
    store.status = 'InProgress'
    store.priority = 'Urgent'
    store.projectTypeIds = ['t1', 't2']
    store.countryIds = ['c1']

    await store.fetch()

    expect(lastParams()).toMatchObject({
      status: 'InProgress',
      priority: 'Urgent',
      projectTypeIds: ['t1', 't2'],
      countryIds: ['c1'],
    })
  })

  it('sends from/to ISO strings when set', async () => {
    const store = useProjectsListStore()
    store.from = '2026-01-01T00:00:00.000Z'
    store.to = '2026-12-31T00:00:00.000Z'

    await store.fetch()

    expect(lastParams()).toMatchObject({
      from: '2026-01-01T00:00:00.000Z',
      to: '2026-12-31T00:00:00.000Z',
    })
  })
})

describe('useProjectsListStore item adoption', () => {
  it('keeps the embedded manager ref, assigned or not', async () => {
    getMock.mockResolvedValue(page({
      items: [
        { id: 'p1', code: 'PRJ-1', manager: { id: 'u1', name: 'Anil Nepal' } },
        { id: 'p2', code: 'PRJ-2', manager: null },
      ],
      totalCount: 2,
      totalPages: 1,
    }))
    const store = useProjectsListStore()

    await store.fetch()

    // The name rides along on the LIST model now, which is what lets the table
    // render a Manager column; null is the unassigned state the em dash marks.
    expect(store.items[0]?.manager).toEqual({ id: 'u1', name: 'Anil Nepal' })
    expect(store.items[1]?.manager).toBeNull()
  })
})

describe('useProjectsListStore filter application', () => {
  it('resets to page 1 on applyFilters', async () => {
    getMock.mockResolvedValue(page({ page: 3, totalCount: 100, totalPages: 5 }))
    const store = useProjectsListStore()
    await store.setPage({ pageNumber: 3, pageSize: 20 })
    expect(store.pageNumber).toBe(3)

    getMock.mockResolvedValue(page({ page: 1 }))
    store.status = 'Planned'
    await store.applyFilters()

    expect(lastParams().pageNumber).toBe(1)
  })

  it('setPage moves page without dropping active filters', async () => {
    const store = useProjectsListStore()
    store.status = 'Planned'
    store.countryIds = ['c1']

    await store.setPage({ pageNumber: 2, pageSize: 50 })

    expect(lastParams()).toMatchObject({
      pageNumber: 2, pageSize: 50, status: 'Planned', countryIds: ['c1'],
    })
  })
})

describe('useProjectsListStore.resetFilters', () => {
  it('clears every filter and reloads page 1', async () => {
    const store = useProjectsListStore()
    store.search = 'x'
    store.status = 'Planned'
    store.priority = 'High'
    store.projectTypeIds = ['t1']
    store.countryIds = ['c1']
    store.from = '2026-01-01T00:00:00.000Z'
    store.to = '2026-12-31T00:00:00.000Z'
    expect(store.hasActiveFilters).toBe(true)

    await store.resetFilters()

    expect(store.hasActiveFilters).toBe(false)
    expect(getMock).toHaveBeenLastCalledWith(ROUTE, { pageNumber: 1, pageSize: 20 })
  })
})

describe('useProjectsListStore.hasActiveFilters', () => {
  it('is false with nothing set and true when any filter is set', () => {
    const store = useProjectsListStore()
    expect(store.hasActiveFilters).toBe(false)
    store.priority = 'High'
    expect(store.hasActiveFilters).toBe(true)
  })

  it('treats a whitespace-only search as inactive', () => {
    const store = useProjectsListStore()
    store.search = '   '
    expect(store.hasActiveFilters).toBe(false)
  })
})

describe('useProjectsListStore.fetch failure', () => {
  it('records an error and leaves the list empty without throwing', async () => {
    getMock.mockRejectedValue(new Error('boom'))
    const store = useProjectsListStore()

    await store.fetch()

    expect(store.items).toEqual([])
    expect(store.error).toBeTruthy()
    expect(store.loading).toBe(false)
  })
})


describe('useProjectsListStore.fetchStatistics', () => {
  it('requests the statistics route with NO params argument', async () => {
    const store = useProjectsListStore()

    await store.fetchStatistics()

    // Exactly one argument. The endpoint reads no query and IGNORES unknown keys
    // rather than rejecting them, so a client that started forwarding filters
    // would keep getting 200s with unchanged figures — silently wrong.
    expect(statsCalls()).toEqual([[STATS_ROUTE]])
  })

  it('sends no params even with every filter set', async () => {
    const store = useProjectsListStore()
    store.search = 'wash'
    store.status = 'InProgress'
    store.priority = 'High'
    store.projectTypeIds = ['t-wash']
    store.countryIds = ['c-ke']
    store.from = '2026-01-01'
    store.to = '2026-12-31'
    await store.setPage({ pageNumber: 3, pageSize: 50 })

    await store.fetchStatistics()

    expect(statsCalls()).toEqual([[STATS_ROUTE]])
  })

  it('stores the payload exactly as received', async () => {
    const store = useProjectsListStore()

    await store.fetchStatistics()

    expect(store.statistics).toEqual(statistics())
    expect(store.statisticsError).toBeNull()
    expect(store.statisticsLoading).toBe(false)
  })

  it('keeps partitions summing to total while the SUMS do not', async () => {
    const store = useProjectsListStore()

    await store.fetchStatistics()
    const s = store.statistics!
    const sum = (buckets: { count: number }[]) => buckets.reduce((n, b) => n + b.count, 0)

    expect(sum(s.byStatus)).toBe(s.total)
    expect(sum(s.byPriority)).toBe(s.total)
    expect(sum(s.byType)).toBe(s.total)
    expect(sum(s.byCountry)).toBe(s.total)
    // `beneficiaries` and `targetQuantity` are sums over a column in OTHER UNITS
    // — people and deliverable units. Any assertion relating them to `total`
    // would be the very arithmetic the spec forbids; the only thing worth
    // pinning is that they are not bounded by it, which a count always is.
    expect(s.beneficiaries).toBeGreaterThan(s.total)
    expect(s.targetQuantity).toBeGreaterThan(s.total)
  })

  it('keeps the orthogonal counters out of the status axis', async () => {
    const store = useProjectsListStore()

    await store.fetchStatistics()
    const s = store.statistics!

    // A paused project keeps its status, so `paused` is counted in byStatus too
    // and there is no Paused bucket to find.
    expect(s.byStatus.some((b) => b.id === 'Paused')).toBe(false)
    expect(s.byStatus.some((b) => b.id === 'Delayed')).toBe(false)
    expect(s.paused).toBeLessThanOrEqual(s.total)
  })

  it('hits the network on every call — no cache, no params-key dedupe', async () => {
    const store = useProjectsListStore()

    await store.fetchStatistics()
    await store.fetchStatistics()

    // `delayed` is computed against the server's clock, so a cached response is
    // not stale-but-true: it is a claim about the present computed in the past.
    expect(statsCalls()).toHaveLength(2)
  })

  it('keeps the previous figures when a refetch fails', async () => {
    const store = useProjectsListStore()
    await store.fetch()
    await store.fetchStatistics()
    const loaded = store.statistics

    getMock.mockRejectedValueOnce(new Error('boom'))
    await store.fetchStatistics()

    expect(store.statistics).toEqual(loaded)
    expect(store.statisticsError).toBeTruthy()
    expect(store.statisticsLoading).toBe(false)
    expect(store.items).toEqual([])
    expect(store.error).toBeNull()
  })
})

describe('useProjectsListStore statistics isolation', () => {
  it('is not refetched by list operations', async () => {
    const store = useProjectsListStore()
    await store.fetchStatistics()

    store.status = 'InProgress'
    await store.applyFilters()
    await store.setPage({ pageNumber: 2, pageSize: 20 })
    await store.resetFilters()
    await store.fetch()

    expect(statsCalls()).toHaveLength(1)
  })
})

/**
 * The phone list's Load more: the next page APPENDED under the rows already
 * read, with the filters still applied.
 */
describe('useProjectsListStore.loadMore', () => {
  const row = (id: string) => ({ id, code: id })

  it('appends the next page, keeping the filters', async () => {
    const store = useProjectsListStore()
    store.status = 'InProgress'
    getMock.mockResolvedValueOnce(page({ items: [row('a')], page: 1, totalCount: 2, totalPages: 2 }))
    await store.fetch()
    getMock.mockResolvedValueOnce(page({ items: [row('b')], page: 2, totalCount: 2, totalPages: 2 }))

    expect(store.hasMore).toBe(true)
    await store.loadMore()

    expect(store.items.map((p) => p.id)).toEqual(['a', 'b'])
    expect(store.pageNumber).toBe(2)
    expect(store.hasMore).toBe(false)
    expect(getMock).toHaveBeenLastCalledWith(ROUTE, expect.objectContaining({ pageNumber: 2, status: 'InProgress' }))
  })

  it('does nothing on the last page', async () => {
    const store = useProjectsListStore()
    getMock.mockResolvedValueOnce(page({ items: [row('a')], page: 1, totalCount: 1, totalPages: 1 }))
    await store.fetch()
    getMock.mockClear()

    await store.loadMore()

    expect(getMock).not.toHaveBeenCalled()
  })

  it('keeps the rows and the page when it fails', async () => {
    const store = useProjectsListStore()
    getMock.mockResolvedValueOnce(page({ items: [row('a')], page: 1, totalCount: 2, totalPages: 2 }))
    await store.fetch()
    getMock.mockRejectedValueOnce(new Error('boom'))

    await store.loadMore()

    expect(store.items.map((p) => p.id)).toEqual(['a'])
    expect(store.pageNumber).toBe(1)
    expect(store.loadingMore).toBe(false)
  })
})
