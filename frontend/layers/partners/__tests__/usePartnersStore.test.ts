import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { usePartnersStore } from '~~/layers/partners/stores/usePartnersStore'

const ROUTE = '/api/partners'
const STATS_ROUTE = '/api/partners/statistics'

function page(overrides: Record<string, unknown> = {}) {
  return {
    items: [],
    page: 1,
    pageSize: 20,
    totalCount: 0,
    totalPages: 0,
    ...overrides,
  }
}

/** The portfolio payload: three scalars, four partitions, two tallies. */
function statistics() {
  return {
    total: 100,
    flagged: 7,
    mouSigned: 62,
    approvedForNewProjects: 48,
    byStatus: [
      { id: 'Draft', name: 'Draft', count: 10 },
      { id: 'Active', name: 'Active', count: 70 },
      { id: 'Suspended', name: 'Suspended', count: 15 },
      { id: 'Archived', name: 'Archived', count: 5 },
    ],
    byRiskLevel: [
      { id: 'Low', name: 'Low', count: 40 },
      { id: 'Medium', name: 'Medium', count: 35 },
      { id: 'High', name: 'High', count: 22 },
      { id: 'Critical', name: 'Critical', count: 3 },
    ],
    byDueDiligenceStatus: [
      { id: 'NotStarted', name: 'Not Started', count: 20 },
      { id: 'InProgress', name: 'In Progress', count: 25 },
      { id: 'Approved', name: 'Approved', count: 50 },
      { id: 'Rejected', name: 'Rejected', count: 5 },
    ],
    byType: [
      { id: 'type-ngo', name: 'NGO', count: 60 },
      { id: 'type-foundation', name: 'Foundation', count: 40 },
    ],
    withRedFlag: [
      { id: 'flag-sanctions', name: 'Sanctions', count: 4 },
      { id: 'flag-governance', name: 'Governance', count: 3 },
    ],
    withOperatingCountry: [
      { id: 'c-ke', name: 'Kenya', count: 28 },
      { id: 'c-sd', name: 'Sudan', count: 22 },
      { id: 'c-au', name: 'Australia', count: 15 },
    ],
  }
}

/** The params object passed to the most recent GET. */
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

describe('usePartnersStore param building', () => {
  it('sends only pagination when no filter is set', async () => {
    const store = usePartnersStore()

    await store.fetch()

    expect(getMock).toHaveBeenCalledWith(ROUTE, { pageNumber: 1, pageSize: 20 })
  })

  it('strips empty search, null selects, and empty arrays', async () => {
    const store = usePartnersStore()
    store.search = '   '
    store.status = null
    store.countryIds = []

    await store.fetch()

    const params = lastParams()
    expect(params).not.toHaveProperty('search')
    expect(params).not.toHaveProperty('status')
    expect(params).not.toHaveProperty('countryIds')
  })

  it('trims the search term before sending it', async () => {
    const store = usePartnersStore()
    store.search = '  aliança  '

    await store.fetch()

    expect(lastParams().search).toBe('aliança')
  })

  it('sends status and riskLevel as enum names (not numbers)', async () => {
    const store = usePartnersStore()
    store.status = 'Active'
    store.riskLevel = 'Low'

    await store.fetch()

    expect(lastParams()).toMatchObject({ status: 'Active', riskLevel: 'Low' })
  })

  it('wraps the single partner type in a one-element partnerTypeIds (OR)', async () => {
    const store = usePartnersStore()
    store.partnerTypeId = 'type-a'

    await store.fetch()

    expect(lastParams().partnerTypeIds).toEqual(['type-a'])
  })

  it('passes catalogue arrays through as arrays (repeated-key AND)', async () => {
    const store = usePartnersStore()
    store.countryIds = ['kenya', 'uganda']
    store.redFlagIds = ['flag-1']

    await store.fetch()

    const params = lastParams()
    expect(params.countryIds).toEqual(['kenya', 'uganda'])
    expect(params.redFlagIds).toEqual(['flag-1'])
  })

  describe('mouSigned tri-state', () => {
    it('omits the param when undefined (Todos)', async () => {
      const store = usePartnersStore()
      store.mouSigned = undefined

      await store.fetch()

      expect(lastParams()).not.toHaveProperty('mouSigned')
    })

    it('sends true for Sim and false for Não', async () => {
      const store = usePartnersStore()

      store.mouSigned = true
      await store.fetch()
      expect(lastParams().mouSigned).toBe(true)

      store.mouSigned = false
      await store.fetch()
      expect(lastParams().mouSigned).toBe(false)
    })
  })
})

describe('usePartnersStore tag filter', () => {
  it('sends the selected tags as tagIds (AND)', async () => {
    const store = usePartnersStore()
    store.tagIds = ['tag-a', 'tag-b']

    await store.fetch()

    expect(lastParams().tagIds).toEqual(['tag-a', 'tag-b'])
  })

  it('omits tagIds when none is selected', async () => {
    const store = usePartnersStore()

    await store.fetch()

    expect(lastParams()).not.toHaveProperty('tagIds')
  })

  it('counts as an active filter', () => {
    const store = usePartnersStore()
    store.tagIds = ['tag-a']

    expect(store.hasActiveFilters).toBe(true)
  })

  it('is cleared by resetFilters', async () => {
    const store = usePartnersStore()
    store.tagIds = ['tag-a']

    await store.resetFilters()

    expect(store.tagIds).toEqual([])
  })

  it('is adopted from a link, one tag or many', () => {
    const store = usePartnersStore()

    store.hydrateFromQuery({ tagIds: 'tag-a' })
    expect(store.tagIds).toEqual(['tag-a'])

    store.hydrateFromQuery({ tagIds: ['tag-a', 'tag-b'] })
    expect(store.tagIds).toEqual(['tag-a', 'tag-b'])
  })
})

describe('usePartnersStore filter application', () => {
  it('resets to page 1 on applyFilters', async () => {
    getMock.mockResolvedValue(page({ page: 3, totalCount: 100, totalPages: 5 }))
    const store = usePartnersStore()
    await store.setPage({ pageNumber: 3, pageSize: 20 })
    expect(store.pageNumber).toBe(3)

    getMock.mockResolvedValue(page({ page: 1 }))
    store.status = 'Active'
    await store.applyFilters()

    expect(lastParams().pageNumber).toBe(1)
  })

  it('setPage moves page without dropping active filters', async () => {
    const store = usePartnersStore()
    store.status = 'Active'
    store.countryIds = ['kenya']

    await store.setPage({ pageNumber: 2, pageSize: 50 })

    expect(lastParams()).toMatchObject({
      pageNumber: 2,
      pageSize: 50,
      status: 'Active',
      countryIds: ['kenya'],
    })
  })
})

describe('usePartnersStore.loadMore', () => {
  const a = { id: 'a', name: 'A' }
  const b = { id: 'b', name: 'B' }

  it('fetches the next page and appends it to the rows already shown', async () => {
    const store = usePartnersStore()
    getMock.mockResolvedValue(page({ items: [a], page: 1, pageSize: 10, totalCount: 2, totalPages: 2 }))
    await store.setPage({ pageNumber: 1, pageSize: 10 })

    getMock.mockResolvedValue(page({ items: [b], page: 2, pageSize: 10, totalCount: 2, totalPages: 2 }))
    await store.loadMore()

    expect(lastParams()).toMatchObject({ pageNumber: 2, pageSize: 10 })
    expect(store.items.map((p) => p.id)).toEqual(['a', 'b'])
    expect(store.pageNumber).toBe(2)
  })

  it('keeps the active filters on the next page', async () => {
    const store = usePartnersStore()
    store.status = 'Active'
    getMock.mockResolvedValue(page({ items: [a], page: 1, totalCount: 2, totalPages: 2 }))
    await store.fetch()

    await store.loadMore()

    expect(lastParams()).toMatchObject({ pageNumber: 2, status: 'Active' })
  })

  it('does nothing once the last page is shown', async () => {
    const store = usePartnersStore()
    getMock.mockResolvedValue(page({ items: [a], page: 1, totalCount: 1, totalPages: 1 }))
    await store.fetch()
    getMock.mockClear()

    await store.loadMore()

    expect(getMock).not.toHaveBeenCalled()
    expect(store.hasMore).toBe(false)
  })

  it('keeps the rows shown when the next page fails', async () => {
    const store = usePartnersStore()
    getMock.mockResolvedValue(page({ items: [a], page: 1, totalCount: 2, totalPages: 2 }))
    await store.fetch()

    getMock.mockRejectedValue(new Error('boom'))
    await store.loadMore()

    expect(store.items.map((p) => p.id)).toEqual(['a'])
    expect(store.pageNumber).toBe(1)
    expect(store.hasMore).toBe(true)
  })
})

describe('usePartnersStore.resetFilters', () => {
  it('clears every filter and reloads page 1', async () => {
    const store = usePartnersStore()
    store.search = 'x'
    store.status = 'Active'
    store.riskLevel = 'High'
    store.partnerTypeId = 'type-a'
    store.mouSigned = true
    store.countryIds = ['kenya']
    store.languageIds = ['sw']
    store.servedProgramAreaIds = ['wash']
    store.judgedProgramAreaIds = ['edu']
    store.redFlagIds = ['flag-1']
    expect(store.hasActiveFilters).toBe(true)

    await store.resetFilters()

    expect(store.hasActiveFilters).toBe(false)
    expect(getMock).toHaveBeenLastCalledWith(ROUTE, { pageNumber: 1, pageSize: 20 })
  })
})

describe('usePartnersStore ordering', () => {
  it('sends nothing until an order is chosen', async () => {
    const store = usePartnersStore()

    await store.fetch()

    // Absent means the endpoint's own default. Restating it on the wire would
    // break the strip-what-is-empty rule every filter follows.
    expect(getMock).toHaveBeenLastCalledWith(ROUTE, { pageNumber: 1, pageSize: 20 })
  })

  it('sends both halves once an order is chosen', async () => {
    const store = usePartnersStore()

    await store.setSort({ sortBy: 'assessmentScore', sortDirection: 'desc' })

    expect(getMock).toHaveBeenLastCalledWith(ROUTE, {
      pageNumber: 1,
      pageSize: 20,
      sortBy: 'assessmentScore',
      sortDirection: 'desc',
    })
  })

  it('returns to page 1 when the order changes', async () => {
    const store = usePartnersStore()
    await store.setPage({ pageNumber: 3, pageSize: 20 })

    await store.setSort({ sortBy: 'assessmentScore', sortDirection: 'asc' })

    // Page 4 of a name-ordered list and page 4 of a score-ordered one share no
    // rows, so carrying the number over keeps a figure and loses its meaning.
    expect(store.pageNumber).toBe(1)
    expect(getMock).toHaveBeenLastCalledWith(ROUTE, expect.objectContaining({ pageNumber: 1 }))
  })

  it('keeps the order when a filter changes', async () => {
    const store = usePartnersStore()
    await store.setSort({ sortBy: 'assessmentScore', sortDirection: 'desc' })

    store.status = 'Active'
    await store.applyFilters()

    expect(getMock).toHaveBeenLastCalledWith(ROUTE, {
      pageNumber: 1,
      pageSize: 20,
      status: 'Active',
      sortBy: 'assessmentScore',
      sortDirection: 'desc',
    })
  })

  it('clearing the order returns to the endpoint default', async () => {
    const store = usePartnersStore()
    await store.setSort({ sortBy: 'name', sortDirection: 'desc' })

    await store.setSort({ sortBy: null, sortDirection: null })

    expect(getMock).toHaveBeenLastCalledWith(ROUTE, { pageNumber: 1, pageSize: 20 })
  })

  it('is NOT a filter', async () => {
    const store = usePartnersStore()

    await store.setSort({ sortBy: 'assessmentScore', sortDirection: 'desc' })

    // Ordering narrows nothing. Counting it here would raise the reset control
    // and turn an empty portfolio into "no partners match your filters".
    expect(store.hasActiveFilters).toBe(false)
  })

  it('survives resetFilters, which clears filters and says so', async () => {
    const store = usePartnersStore()
    await store.setSort({ sortBy: 'assessmentScore', sortDirection: 'desc' })
    store.status = 'Active'

    await store.resetFilters()

    // The control says FILTERS. The user chose the order separately, and
    // reverting it would undo something they never asked to undo.
    expect(store.sortBy).toBe('assessmentScore')
    expect(getMock).toHaveBeenLastCalledWith(ROUTE, {
      pageNumber: 1,
      pageSize: 20,
      sortBy: 'assessmentScore',
      sortDirection: 'desc',
    })
  })
})

describe('usePartnersStore.hydrateFromQuery', () => {
  it('adopts an order from the link', () => {
    const store = usePartnersStore()

    store.hydrateFromQuery({ sortBy: 'assessmentScore', sortDirection: 'desc' })

    expect(store.sortBy).toBe('assessmentScore')
    expect(store.sortDirection).toBe('desc')
  })

  it('ignores an order it does not recognise', () => {
    const store = usePartnersStore()

    store.hydrateFromQuery({ sortBy: 'createdOnUtc', sortDirection: 'sideways' })

    // The endpoint falls back on an unknown `sortBy` WITHOUT erroring, so
    // adopting it would leave the control naming an order the list disobeys.
    expect(store.sortBy).toBeNull()
    expect(store.sortDirection).toBeNull()
  })

  it('adopts the programme-area filters it used to drop', () => {
    const store = usePartnersStore()

    store.hydrateFromQuery({
      servedProgramAreaIds: ['wash'],
      judgedProgramAreaIds: ['edu', 'health'],
    })

    // The refs existed all along and were never read back, so a dashboard
    // figure narrowed by programme area opened unfiltered.
    expect(store.servedProgramAreaIds).toEqual(['wash'])
    expect(store.judgedProgramAreaIds).toEqual(['edu', 'health'])
  })

  it('adopts the new-projects gate, which has no control', () => {
    const store = usePartnersStore()

    store.hydrateFromQuery({ approvedForNewProjects: 'false' })

    expect(store.approvedForNewProjects).toBe(false)
  })

  it('leaves the gate unset for anything but the two spellings', () => {
    const store = usePartnersStore()

    store.hydrateFromQuery({ approvedForNewProjects: 'yes' })

    expect(store.approvedForNewProjects).toBeUndefined()
  })
})

describe('usePartnersStore.hasActiveFilters', () => {
  it('is false with no filters and true when any is set', () => {
    const store = usePartnersStore()
    expect(store.hasActiveFilters).toBe(false)

    store.mouSigned = false // false is still an active filter, not "unset"
    expect(store.hasActiveFilters).toBe(true)
  })

  it('treats a whitespace-only search as inactive', () => {
    const store = usePartnersStore()
    store.search = '   '
    expect(store.hasActiveFilters).toBe(false)
  })
})

describe('usePartnersStore.fetch failure', () => {
  it('records an error and leaves the list empty without throwing', async () => {
    getMock.mockRejectedValue(new Error('boom'))
    const store = usePartnersStore()

    await store.fetch()

    expect(store.items).toEqual([])
    expect(store.error).toBeTruthy()
    expect(store.loading).toBe(false)
  })
})

describe('usePartnersStore.fetchStatistics', () => {
  it('requests the statistics route with NO params argument', async () => {
    const store = usePartnersStore()

    await store.fetchStatistics()

    // Exactly one argument. The endpoint reads no query, and it IGNORES unknown
    // keys rather than rejecting them — so a client that started forwarding this
    // store's eleven filters would keep getting 200s with unchanged figures.
    // Silently wrong is what this assertion exists to catch.
    expect(statsCalls()).toEqual([[STATS_ROUTE]])
  })

  it('sends no params even with every filter set', async () => {
    const store = usePartnersStore()
    store.search = 'aid'
    store.status = 'Active'
    store.riskLevel = 'High'
    store.partnerTypeId = 'type-ngo'
    store.mouSigned = true
    store.countryIds = ['c-ke']
    store.languageIds = ['l-en']
    store.servedProgramAreaIds = ['pa-1']
    store.judgedProgramAreaIds = ['pa-2']
    store.redFlagIds = ['flag-sanctions']
    await store.setPage({ pageNumber: 3, pageSize: 50 })

    await store.fetchStatistics()

    expect(statsCalls()).toEqual([[STATS_ROUTE]])
  })

  it('stores the payload exactly as received', async () => {
    const store = usePartnersStore()

    await store.fetchStatistics()

    expect(store.statistics).toEqual(statistics())
    expect(store.statisticsError).toBeNull()
    expect(store.statisticsLoading).toBe(false)
  })

  it('keeps partitions summing to total and leaves the tallies alone', async () => {
    const store = usePartnersStore()

    await store.fetchStatistics()
    const s = store.statistics!
    const sum = (buckets: { count: number }[]) => buckets.reduce((n, b) => n + b.count, 0)

    expect(sum(s.byStatus)).toBe(s.total)
    expect(sum(s.byRiskLevel)).toBe(s.total)
    expect(sum(s.byDueDiligenceStatus)).toBe(s.total)
    expect(sum(s.byType)).toBe(s.total)
    // A tally counts partner-link pairs, so its sum is unrelated to `total` and
    // to `flagged` — 7 flagged partners against 7 partner-flag pairs here is a
    // coincidence of the fixture, not a derivation.
    expect(sum(s.withOperatingCountry)).not.toBe(s.total)
  })

  it('hits the network on every call — no cache, no params-key dedupe', async () => {
    const store = usePartnersStore()

    await store.fetchStatistics()
    await store.fetchStatistics()

    // With no parameters an identity guard has a CONSTANT key: it would skip
    // every call after the first and freeze the figures for the store's life.
    expect(statsCalls()).toHaveLength(2)
  })

  it('keeps the previous figures when a refetch fails', async () => {
    const store = usePartnersStore()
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
    expect(store.error).toBeNull()
  })
})

describe('usePartnersStore statistics isolation', () => {
  it('is not refetched by list operations', async () => {
    const store = usePartnersStore()
    await store.fetchStatistics()

    store.status = 'Active'
    await store.applyFilters()
    await store.setPage({ pageNumber: 2, pageSize: 20 })
    await store.resetFilters()
    await store.fetch()

    expect(statsCalls()).toHaveLength(1)
  })
})
