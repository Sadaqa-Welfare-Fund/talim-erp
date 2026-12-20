import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

// The scope filter reads the caller's LOCAL user id. A plain `{ value }` holder
// rather than a real `ref`: `vi.hoisted` runs before module imports initialise,
// so `ref` is not reachable here — and the store only ever READS `.value`, so
// reactivity buys nothing. Mutable so a test can null it out and exercise the
// unmirrored-account path.
const myUserId = vi.hoisted(() => ({ value: 'u-me' as string | null }))
mockNuxtImport('useMyAccess', () => () => ({ id: myUserId }))

import { OPEN_STATUS, useTasksListStore } from '~~/layers/tasks/stores/useTasksListStore'

const ROUTE = '/api/tasks'
const STATS_ROUTE = '/api/tasks/statistics'

function page(overrides: Record<string, unknown> = {}) {
  return { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0, ...overrides }
}

/**
 * Two OVERLAPPING counters, four partitions — one of them derived from no
 * column — and a tally. The fixture is built so `blocked` and `overdue` cannot
 * be read as disjoint: 22 + 65 exceeds neither the total nor anything else
 * meaningful, and both are simply `<= total`.
 */
function statistics() {
  return {
    total: 480,
    blocked: 22,
    overdue: 65,
    byStatus: [
      { id: 'Pending', name: 'Pending', count: 200 },
      { id: 'InProgress', name: 'In Progress', count: 180 },
      { id: 'Completed', name: 'Completed', count: 90 },
      { id: 'Cancelled', name: 'Cancelled', count: 10 },
    ],
    byPriority: [
      { id: 'Low', name: 'Low', count: 120 },
      { id: 'Medium', name: 'Medium', count: 210 },
      { id: 'High', name: 'High', count: 130 },
      { id: 'Urgent', name: 'Urgent', count: 20 },
    ],
    byType: [
      { id: 't-call', name: 'Call', count: 300 },
      { id: 't-visit', name: 'Visit', count: 180 },
    ],
    byOwnerKind: [
      { id: 'Partner', name: 'Partner', count: 300 },
      { id: 'Campaign', name: 'Campaign', count: 80 },
      { id: 'Project', name: 'Project', count: 100 },
      { id: 'Contact', name: 'Contact', count: 0 },
    ],
    withTag: [
      { id: 'tag-urgent', name: 'Urgent', count: 95 },
      { id: 'tag-field', name: 'Field', count: 60 },
      { id: 'tag-followup', name: 'Follow-up', count: 42 },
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
  myUserId.value = 'u-me'
})

describe('useTasksListStore scope', () => {
  it('defaults to the caller’s own tasks', async () => {
    const store = useTasksListStore()
    expect(store.scope).toBe('mine')

    await store.fetch()

    expect(getMock).toHaveBeenCalledWith(ROUTE, {
      pageNumber: 1,
      pageSize: 20,
      assigneeUserIds: ['u-me'],
      liveOnly: true,
    })
  })

  it('omits assigneeUserIds entirely when scoped to all', async () => {
    const store = useTasksListStore()
    store.scope = 'all'

    await store.fetch()

    expect(lastParams()).not.toHaveProperty('assigneeUserIds')
  })

  it('omits assigneeUserIds when the caller has no local user id', async () => {
    // An account not yet mirrored locally: `[null]` would be a malformed filter,
    // so the list loads unscoped instead.
    myUserId.value = null
    const store = useTasksListStore()

    await store.fetch()

    expect(lastParams()).not.toHaveProperty('assigneeUserIds')
    expect(lastParams()).toEqual({ pageNumber: 1, pageSize: 20, liveOnly: true })
  })
})

describe('useTasksListStore Open status', () => {
  it('starts on Open and sends it as liveOnly, never as a status', async () => {
    const store = useTasksListStore()
    expect(store.status).toBe(OPEN_STATUS)

    await store.fetch()

    expect(lastParams()).toMatchObject({ liveOnly: true })
    expect(lastParams()).not.toHaveProperty('status')
  })

  it('sends a catalogue status by name and drops liveOnly', async () => {
    const store = useTasksListStore()
    store.status = 'Completed'

    await store.fetch()

    expect(lastParams()).toMatchObject({ status: 'Completed' })
    expect(lastParams()).not.toHaveProperty('liveOnly')
  })

  it('omits both when the status is cleared', async () => {
    const store = useTasksListStore()
    store.status = null

    await store.fetch()

    expect(lastParams()).not.toHaveProperty('status')
    expect(lastParams()).not.toHaveProperty('liveOnly')
  })

  it('treats Open as the default: not active, and where reset returns', async () => {
    const store = useTasksListStore()
    expect(store.hasActiveFilters).toBe(false)

    store.status = null
    expect(store.hasActiveFilters).toBe(true)

    await store.resetFilters()
    expect(store.status).toBe(OPEN_STATUS)
    expect(store.hasActiveFilters).toBe(false)
  })

  it('hydrates Open and a catalogue status from the query', () => {
    const store = useTasksListStore()
    store.hydrateFromQuery({ status: 'Pending' })
    expect(store.status).toBe('Pending')

    store.hydrateFromQuery({ status: 'Open' })
    expect(store.status).toBe(OPEN_STATUS)
  })
})

describe('useTasksListStore param building', () => {
  it('strips empties: never a blank search, enum, empty array, or null date', async () => {
    const store = useTasksListStore()
    store.scope = 'all'
    store.search = '   '
    store.status = null
    store.priority = null
    store.taskTypeIds = []
    store.tagIds = []
    store.blocked = undefined
    store.overdueOnly = false

    await store.fetch()

    const p = lastParams()
    for (const k of [
      'search', 'status', 'priority', 'taskTypeIds', 'tagIds',
      'blocked', 'overdueOnly', 'dueFrom', 'dueTo', 'assigneeUserIds',
    ]) {
      expect(p).not.toHaveProperty(k)
    }
    expect(p).toEqual({ pageNumber: 1, pageSize: 20 })
  })

  it('sends status/priority as enum names and the id filters as arrays', async () => {
    const store = useTasksListStore()
    store.status = 'InProgress'
    store.priority = 'Urgent'
    store.taskTypeIds = ['t1', 't2']
    store.tagIds = ['g1']

    await store.fetch()

    expect(lastParams()).toMatchObject({
      status: 'InProgress',
      priority: 'Urgent',
      taskTypeIds: ['t1', 't2'],
      tagIds: ['g1'],
    })
  })

  it('sends blocked true and false distinctly, and omits only undefined', async () => {
    const store = useTasksListStore()

    store.blocked = true
    await store.fetch()
    expect(lastParams()).toMatchObject({ blocked: true })

    // `false` is a real query ("only unblocked"), not an unset filter.
    store.blocked = false
    await store.fetch()
    expect(lastParams()).toMatchObject({ blocked: false })

    store.blocked = undefined
    await store.fetch()
    expect(lastParams()).not.toHaveProperty('blocked')
  })

  it('sends overdueOnly only when true', async () => {
    const store = useTasksListStore()

    store.overdueOnly = true
    await store.fetch()
    expect(lastParams()).toMatchObject({ overdueOnly: true })

    store.overdueOnly = false
    await store.fetch()
    expect(lastParams()).not.toHaveProperty('overdueOnly')
  })

  it('sends dueFrom/dueTo as plain dates, independently', async () => {
    const store = useTasksListStore()
    store.dueFrom = '2026-01-01'

    await store.fetch()

    // `YYYY-MM-DD`, no time and no zone. The endpoint binds these as `DateOnly`
    // and 400s on a timestamp — this test previously pinned the format that now
    // fails. The store only forwards what it is handed; `TaskFilters` is what
    // produces the string, via `toIsoDate` rather than `toISOString`.
    expect(lastParams()).toMatchObject({ dueFrom: '2026-01-01' })
    expect(lastParams()).not.toHaveProperty('dueTo')
  })

  it('sends a single-day window as an equal pair', async () => {
    const store = useTasksListStore()
    store.dueFrom = '2026-03-14'
    store.dueTo = '2026-03-14'

    await store.fetch()

    // Both bounds are inclusive, so from === to is a usable query for one day —
    // not the empty range it would be if these were instants at midnight.
    expect(lastParams()).toMatchObject({ dueFrom: '2026-03-14', dueTo: '2026-03-14' })
  })

  it('trims the search term', async () => {
    const store = useTasksListStore()
    store.search = '  review  '

    await store.fetch()

    expect(lastParams()).toMatchObject({ search: 'review' })
  })
})

describe('useTasksListStore active-filter state', () => {
  it('is inactive at the defaults, including the personal scope', async () => {
    const store = useTasksListStore()
    expect(store.hasActiveFilters).toBe(false)
  })

  it('counts a widened scope as an active filter', async () => {
    const store = useTasksListStore()
    store.scope = 'all'
    expect(store.hasActiveFilters).toBe(true)
  })

  it('counts blocked:false as active even though it is falsy', async () => {
    const store = useTasksListStore()
    store.blocked = false
    expect(store.hasActiveFilters).toBe(true)
  })

  it('reset returns the scope to mine and clears everything else', async () => {
    const store = useTasksListStore()
    store.scope = 'all'
    store.search = 'review'
    store.status = 'Pending'
    store.priority = 'High'
    store.taskTypeIds = ['t1']
    store.tagIds = ['g1']
    store.blocked = false
    store.overdueOnly = true
    store.dueFrom = '2026-01-01'
    store.dueTo = '2026-12-31'

    await store.resetFilters()

    // Reset brings the caller BACK to their own queue rather than widening away
    // from it — the default is `mine`, and active means "differs from default".
    expect(store.scope).toBe('mine')
    expect(store.hasActiveFilters).toBe(false)
    expect(lastParams()).toEqual({
      pageNumber: 1,
      pageSize: 20,
      assigneeUserIds: ['u-me'],
      liveOnly: true,
    })
  })
})

describe('useTasksListStore pagination', () => {
  it('resets to page 1 on applyFilters', async () => {
    getMock.mockResolvedValue(page({ page: 3, totalCount: 100, totalPages: 5 }))
    const store = useTasksListStore()
    await store.setPage({ pageNumber: 3, pageSize: 20 })
    expect(store.pageNumber).toBe(3)

    getMock.mockResolvedValue(page({ page: 1 }))
    store.status = 'Pending'
    await store.applyFilters()

    expect(lastParams().pageNumber).toBe(1)
  })

  it('setPage moves page without dropping active filters', async () => {
    const store = useTasksListStore()
    store.status = 'Pending'
    store.tagIds = ['g1']

    await store.setPage({ pageNumber: 2, pageSize: 50 })

    expect(lastParams()).toMatchObject({
      pageNumber: 2,
      pageSize: 50,
      status: 'Pending',
      tagIds: ['g1'],
    })
  })
})

describe('useTasksListStore failure handling', () => {
  it('keeps the rows on screen when a page change fails', async () => {
    getMock.mockResolvedValue(page({
      items: [{ id: 't1', title: 'Review partner application' }],
      totalCount: 1,
      totalPages: 1,
    }))
    const store = useTasksListStore()
    await store.fetch()
    expect(store.items).toHaveLength(1)

    getMock.mockRejectedValue(new Error('Network down'))
    await store.setPage({ pageNumber: 3, pageSize: 20 })

    // The list the user is reading survives; useApi already surfaced the toast.
    expect(store.items).toHaveLength(1)
    expect(store.error).toBe('Network down')
    expect(store.loading).toBe(false)
  })
})


describe('useTasksListStore.fetchStatistics', () => {
  it('requests the statistics route with NO params argument', async () => {
    const store = useTasksListStore()

    await store.fetchStatistics()

    expect(statsCalls()).toEqual([[STATS_ROUTE]])
  })

  it('sends no params even with every filter set and either scope', async () => {
    const store = useTasksListStore()
    store.scope = 'mine'
    store.search = 'call'
    store.status = 'Pending'
    store.priority = 'Urgent'
    store.taskTypeIds = ['t-call']
    store.tagIds = ['tag-field']
    store.blocked = true
    store.overdueOnly = true
    store.dueFrom = '2026-01-01'
    store.dueTo = '2026-12-31'
    await store.setPage({ pageNumber: 3, pageSize: 50 })

    await store.fetchStatistics()
    store.scope = 'all'
    await store.fetchStatistics()

    // Scope is the one filter a reader might expect to narrow these figures.
    // It does not: the endpoint is organisation-wide, which is why the page
    // states that beside the strip.
    expect(statsCalls()).toEqual([[STATS_ROUTE], [STATS_ROUTE]])
  })

  it('stores the payload exactly as received', async () => {
    const store = useTasksListStore()

    await store.fetchStatistics()

    expect(store.statistics).toEqual(statistics())
    expect(store.statisticsError).toBeNull()
    expect(store.statisticsLoading).toBe(false)
  })

  it('keeps every partition summing to total, including the derived one', async () => {
    const store = useTasksListStore()

    await store.fetchStatistics()
    const s = store.statistics!
    const sum = (buckets: { count: number }[]) => buckets.reduce((n, b) => n + b.count, 0)

    expect(sum(s.byStatus)).toBe(s.total)
    expect(sum(s.byPriority)).toBe(s.total)
    expect(sum(s.byType)).toBe(s.total)
    // byOwnerKind has no backing column — it sums by AGGREGATE INVARIANT. A
    // shortfall would be a defect to surface, never something the client closes
    // with a synthetic bucket, so there is no "Other" to find here either.
    expect(sum(s.byOwnerKind)).toBe(s.total)
    expect(s.byOwnerKind.some((b) => b.id === 'Other' || b.id === 'Unassigned')).toBe(false)
    // A tally counts task-tag pairs; its sum relates to nothing.
    expect(sum(s.withTag)).not.toBe(s.total)
  })

  it('treats blocked and overdue as overlapping, not partitioning', async () => {
    const store = useTasksListStore()

    await store.fetchStatistics()
    const s = store.statistics!

    // Deliberately NOT asserting anything about `blocked + overdue`: they
    // overlap, so their sum has no meaning to pin. What holds is that each is
    // bounded by the total and neither appears as a status bucket.
    expect(s.blocked).toBeLessThanOrEqual(s.total)
    expect(s.overdue).toBeLessThanOrEqual(s.total)
    expect(s.byStatus.some((b) => b.id === 'Blocked' || b.id === 'Overdue')).toBe(false)
  })

  it('keeps a tag named Urgent distinct from the Urgent priority bucket', async () => {
    const store = useTasksListStore()

    await store.fetchStatistics()
    const s = store.statistics!
    const tag = s.withTag.find((b) => b.name === 'Urgent')!
    const priority = s.byPriority.find((b) => b.id === 'Urgent')!

    expect(tag.count).not.toBe(priority.count)
  })

  it('hits the network on every call — no cache, no params-key dedupe', async () => {
    const store = useTasksListStore()

    await store.fetchStatistics()
    await store.fetchStatistics()

    // `overdue` moves with the server's clock, so a cached response is a claim
    // about the present computed in the past.
    expect(statsCalls()).toHaveLength(2)
  })

  it('keeps the previous figures when a refetch fails', async () => {
    const store = useTasksListStore()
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

describe('useTasksListStore statistics isolation', () => {
  it('is not refetched by list operations or a scope change', async () => {
    const store = useTasksListStore()
    await store.fetchStatistics()

    store.scope = 'all'
    await store.applyFilters()
    store.overdueOnly = true
    await store.applyFilters()
    await store.setPage({ pageNumber: 2, pageSize: 20 })
    await store.resetFilters()
    await store.fetch()

    expect(statsCalls()).toHaveLength(1)
  })
})
