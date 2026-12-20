import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { useContactsListStore } from '~~/layers/contacts/stores/useContactsListStore'

const ROUTE = '/api/contacts'
const STATS_ROUTE = '/api/contacts/statistics'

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

/**
 * The counts payload: five scalars, three partitions, one tally, and NO status
 * axis — a contact has an active flag, not a lifecycle.
 */
function statistics() {
  return {
    total: 340,
    active: 312,
    linkedToPartner: 280,
    primaryForPartner: 74,
    whatsappReachable: 190,
    emergencyContactOnFile: 45,
    byContactType: [
      { id: 'Primary', name: 'Primary', count: 120 },
      { id: 'Finance', name: 'Finance', count: 85 },
      { id: 'Technical', name: 'Technical', count: 60 },
      { id: 'Operations', name: 'Operations', count: 50 },
      { id: 'Emergency', name: 'Emergency', count: 0 },
      { id: 'Other', name: 'Other', count: 25 },
    ],
    byPreferredChannel: [
      { id: 'Phone', name: 'Phone', count: 100 },
      { id: 'Email', name: 'Email', count: 180 },
      { id: 'WhatsApp', name: 'WhatsApp', count: 60 },
    ],
    byCountry: [
      { id: 'c-ke', name: 'Kenya', count: 180 },
      { id: 'c-sd', name: 'Sudan', count: 110 },
      { id: 'c-au', name: 'Australia', count: 50 },
    ],
    withLanguage: [
      { id: 'l-ar', name: 'Arabic', count: 210 },
      { id: 'l-sw', name: 'Swahili', count: 150 },
      { id: 'l-en', name: 'English', count: 140 },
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

describe('useContactsListStore param building', () => {
  it('defaults to active contacts only', async () => {
    const store = useContactsListStore()

    await store.fetch()

    expect(getMock).toHaveBeenCalledWith(ROUTE, { pageNumber: 1, pageSize: 20, isActive: true })
  })

  it('strips empty search and undefined isActive', async () => {
    const store = useContactsListStore()
    store.search = '   '
    store.isActive = undefined

    await store.fetch()

    const params = lastParams()
    expect(params).not.toHaveProperty('search')
    expect(params).not.toHaveProperty('isActive')
  })

  it('trims the search term before sending it', async () => {
    const store = useContactsListStore()
    store.search = '  amina  '

    await store.fetch()

    expect(lastParams().search).toBe('amina')
  })

  it('sends isActive as a boolean, including false (inactive only)', async () => {
    const store = useContactsListStore()

    store.isActive = true
    await store.fetch()
    expect(lastParams().isActive).toBe(true)

    store.isActive = false
    await store.fetch()
    expect(lastParams().isActive).toBe(false)
  })

  it('passes country and language ids through as arrays, omitting empty ones', async () => {
    const store = useContactsListStore()
    store.countryIds = ['c1', 'c2']
    store.languageIds = []

    await store.fetch()

    const params = lastParams()
    expect(params.countryIds).toEqual(['c1', 'c2'])
    expect(params).not.toHaveProperty('languageIds')
  })
})

describe('useContactsListStore filter application', () => {
  it('resets to page 1 on applyFilters', async () => {
    getMock.mockResolvedValue(page({ page: 3, totalCount: 100, totalPages: 5 }))
    const store = useContactsListStore()
    await store.setPage({ pageNumber: 3, pageSize: 20 })
    expect(store.pageNumber).toBe(3)

    getMock.mockResolvedValue(page({ page: 1 }))
    store.isActive = true
    await store.applyFilters()

    expect(lastParams().pageNumber).toBe(1)
  })

  it('setPage moves page without dropping active filters', async () => {
    const store = useContactsListStore()
    store.isActive = true
    store.search = 'amina'

    await store.setPage({ pageNumber: 2, pageSize: 50 })

    expect(lastParams()).toMatchObject({
      pageNumber: 2,
      pageSize: 50,
      isActive: true,
      search: 'amina',
    })
  })
})

describe('useContactsListStore.resetFilters', () => {
  it('returns every filter to its default (Active) and reloads page 1', async () => {
    const store = useContactsListStore()
    store.search = 'x'
    store.isActive = false
    expect(store.hasActiveFilters).toBe(true)

    await store.resetFilters()

    expect(store.hasActiveFilters).toBe(false)
    expect(store.isActive).toBe(true)
    expect(getMock).toHaveBeenLastCalledWith(ROUTE, { pageNumber: 1, pageSize: 20, isActive: true })
  })
})

describe('useContactsListStore.hasActiveFilters', () => {
  it('is false with no filters and true when any is set', () => {
    const store = useContactsListStore()
    expect(store.hasActiveFilters).toBe(false)

    store.isActive = false // false is still an active filter, not "unset"
    expect(store.hasActiveFilters).toBe(true)

    store.isActive = undefined // All moves off the Active default
    expect(store.hasActiveFilters).toBe(true)
  })

  it('treats a whitespace-only search as inactive', () => {
    const store = useContactsListStore()
    store.search = '   '
    expect(store.hasActiveFilters).toBe(false)
  })
})

describe('useContactsListStore.fetch failure', () => {
  it('records an error and leaves the list empty without throwing', async () => {
    getMock.mockRejectedValue(new Error('boom'))
    const store = useContactsListStore()

    await store.fetch()

    expect(store.items).toEqual([])
    expect(store.error).toBeTruthy()
    expect(store.loading).toBe(false)
  })
})


describe('useContactsListStore.fetchStatistics', () => {
  it('requests the statistics route with NO params argument', async () => {
    const store = useContactsListStore()

    await store.fetchStatistics()

    // Exactly one argument. The endpoint reads no query and IGNORES unknown keys
    // rather than rejecting them, so a client that started forwarding filters
    // would keep getting 200s with unchanged figures — silently wrong.
    expect(statsCalls()).toEqual([[STATS_ROUTE]])
  })

  it('sends no params even with every filter set', async () => {
    const store = useContactsListStore()
    store.search = 'amina'
    store.isActive = true
    store.countryIds = ['c-ke']
    store.languageIds = ['l-ar']
    await store.setPage({ pageNumber: 3, pageSize: 50 })

    await store.fetchStatistics()

    expect(statsCalls()).toEqual([[STATS_ROUTE]])
  })

  it('stores the payload exactly as received', async () => {
    const store = useContactsListStore()

    await store.fetchStatistics()

    expect(store.statistics).toEqual(statistics())
    expect(store.statisticsError).toBeNull()
    expect(store.statisticsLoading).toBe(false)
  })

  it('keeps every partition summing to total while the tally does not', async () => {
    const store = useContactsListStore()

    await store.fetchStatistics()
    const s = store.statistics!
    const sum = (buckets: { count: number }[]) => buckets.reduce((n, b) => n + b.count, 0)

    expect(sum(s.byContactType)).toBe(s.total)
    expect(sum(s.byPreferredChannel)).toBe(s.total)
    // byCountry is a PARTITION here — one country per contact — where partners'
    // country axis is a tally. The prefix, not the concept, decides.
    expect(sum(s.byCountry)).toBe(s.total)
    // withLanguage counts contact-language pairs, so its sum is unrelated.
    expect(sum(s.withLanguage)).toBeGreaterThan(s.total)
  })

  it('keeps the two lookalike pairs distinct', async () => {
    const store = useContactsListStore()

    await store.fetchStatistics()
    const s = store.statistics!
    const bucket = (axis: { id: string, count: number }[], id: string) =>
      axis.find((b) => b.id === id)!.count

    // A category several contacts may share vs the partner's designation of one.
    expect(bucket(s.byContactType, 'Primary')).not.toBe(s.primaryForPartner)
    // Prefers WhatsApp vs has a WhatsApp number.
    expect(bucket(s.byPreferredChannel, 'WhatsApp')).not.toBe(s.whatsappReachable)
    // total counts inactive contacts too.
    expect(s.active).toBeLessThan(s.total)
  })

  it('hits the network on every call — no cache, no params-key dedupe', async () => {
    const store = useContactsListStore()

    await store.fetchStatistics()
    await store.fetchStatistics()

    expect(statsCalls()).toHaveLength(2)
  })

  it('keeps the previous figures when a refetch fails', async () => {
    const store = useContactsListStore()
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

describe('useContactsListStore statistics isolation', () => {
  it('is not refetched by list operations', async () => {
    const store = useContactsListStore()
    await store.fetchStatistics()

    store.isActive = false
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
describe('useContactsListStore.loadMore', () => {
  const row = (id: string) => ({ id, name: id })

  it('appends the next page, keeping the filters', async () => {
    const store = useContactsListStore()
    store.isActive = true
    getMock.mockResolvedValueOnce(page({ items: [row('a')], page: 1, totalCount: 2, totalPages: 2 }))
    await store.fetch()
    getMock.mockResolvedValueOnce(page({ items: [row('b')], page: 2, totalCount: 2, totalPages: 2 }))

    expect(store.hasMore).toBe(true)
    await store.loadMore()

    expect(store.items.map((c) => c.id)).toEqual(['a', 'b'])
    expect(store.pageNumber).toBe(2)
    expect(store.hasMore).toBe(false)
    expect(getMock).toHaveBeenLastCalledWith(ROUTE, expect.objectContaining({ pageNumber: 2, isActive: true }))
  })

  it('does nothing on the last page', async () => {
    const store = useContactsListStore()
    getMock.mockResolvedValueOnce(page({ items: [row('a')], page: 1, totalCount: 1, totalPages: 1 }))
    await store.fetch()
    getMock.mockClear()

    await store.loadMore()

    expect(getMock).not.toHaveBeenCalled()
  })

  it('keeps the rows and the page when it fails', async () => {
    const store = useContactsListStore()
    getMock.mockResolvedValueOnce(page({ items: [row('a')], page: 1, totalCount: 2, totalPages: 2 }))
    await store.fetch()
    getMock.mockRejectedValueOnce(new Error('boom'))

    await store.loadMore()

    expect(store.items.map((c) => c.id)).toEqual(['a'])
    expect(store.pageNumber).toBe(1)
    expect(store.loadingMore).toBe(false)
  })
})
