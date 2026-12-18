import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
const delMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, del: delMock, post: postMock }))

import { useNotesListStore } from '~~/layers/notes/stores/useNotesListStore'

const ROUTE = '/api/notes'
const STATS_ROUTE = '/api/notes/statistics'

/** Every owner array the endpoint accepts — what must NEVER be sent together. */
const OWNER_PARAMS = ['partnerIds', 'campaignIds', 'projectIds', 'contactIds', 'taskIds'] as const

function page(overrides: Record<string, unknown> = {}) {
  // `pageSize` echoes the store's DEFAULT (five, not twenty — notes are prose).
  // The store adopts whatever the response reports, so a fixture disagreeing with
  // the default would silently rewrite it mid-test.
  return { items: [], page: 1, pageSize: 5, totalCount: 0, totalPages: 0, ...overrides }
}
/**
 * Three fields, and `retracted` is the odd one: it counts notes OUTSIDE `total`
 * — soft-deleted rows no read reaches — so no assertion here relates the two.
 * The five owner-kind buckets DO sum to `total`, by construction on the server.
 */
function statistics() {
  return {
    total: 1240,
    retracted: 37,
    byOwnerKind: [
      { id: 'Partner', name: 'Partner', count: 500 },
      { id: 'Campaign', name: 'Campaign', count: 120 },
      { id: 'Project', name: 'Project', count: 380 },
      { id: 'Contact', name: 'Contact', count: 190 },
      { id: 'Task', name: 'Task', count: 50 },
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
  delMock.mockReset()
  postMock.mockReset()
  // One mock, two endpoints — dispatched by URL so a test can tell them apart.
  getMock.mockImplementation((url: string) =>
    Promise.resolve(url === STATS_ROUTE ? statistics() : page()),
  )
  delMock.mockResolvedValue(undefined)
  postMock.mockResolvedValue({ id: 'n-new' })
})

describe('useNotesListStore owner filter', () => {
  it('sends exactly one owner array, whichever kind is chosen', async () => {
    const store = useNotesListStore()

    for (const [kind, param] of [
      ['partner', 'partnerIds'],
      ['campaign', 'campaignIds'],
      ['project', 'projectIds'],
      ['contact', 'contactIds'],
      ['task', 'taskIds'],
    ] as const) {
      store.owner = { kind, id: `${kind}-1` }
      await store.fetch()

      const p = lastParams()
      expect(p).toMatchObject({ [param]: [`${kind}-1`] })

      // THE property this store exists to guarantee. The endpoint ORs its owner
      // filters ACROSS parameters, so two would WIDEN the result where the reader
      // expects narrowing — the "too many notes" report. One owner in, one array
      // out, and no path here can set a second.
      for (const other of OWNER_PARAMS.filter((x) => x !== param)) {
        expect(p).not.toHaveProperty(other)
      }
    }
  })

  it('leaves no owner filter behind when the kind changes', async () => {
    const store = useNotesListStore()

    store.owner = { kind: 'partner', id: 'p1' }
    await store.fetch()
    expect(lastParams()).toHaveProperty('partnerIds')

    store.owner = { kind: 'project', id: 'pr1' }
    await store.fetch()

    // Params are rebuilt per request rather than amended, so the previous kind's
    // array cannot survive a switch.
    expect(lastParams()).toMatchObject({ projectIds: ['pr1'] })
    expect(lastParams()).not.toHaveProperty('partnerIds')
  })

  it('omits every owner array when no record is chosen', async () => {
    const store = useNotesListStore()
    await store.fetch()

    expect(getMock).toHaveBeenCalledWith(ROUTE, expect.anything())
    for (const param of OWNER_PARAMS) {
      expect(lastParams()).not.toHaveProperty(param)
    }
  })
})

describe('useNotesListStore param building', () => {
  it('strips empties: no blank search, null author, or null date', async () => {
    const store = useNotesListStore()
    store.search = '   '
    store.authorUserId = null
    store.createdFrom = null
    store.createdTo = null

    await store.fetch()

    const p = lastParams()
    for (const k of ['search', 'authorUserIds', 'createdFrom', 'createdTo']) {
      expect(p).not.toHaveProperty(k)
    }
    expect(p).toEqual({ pageNumber: 1, pageSize: 5 })
  })

  it('trims the search term', async () => {
    const store = useNotesListStore()
    store.search = '  withdrew  '

    await store.fetch()

    expect(lastParams()).toMatchObject({ search: 'withdrew' })
  })

  it('sends the single author as an array of one', async () => {
    const store = useNotesListStore()
    store.authorUserId = 'u-me'

    await store.fetch()

    // `UserPicker` holds one id; the wire format is an array. The conversion
    // lives in the store rather than leaking a fake array into the control.
    expect(lastParams()).toMatchObject({ authorUserIds: ['u-me'] })
  })

  it('passes date bounds through as plain dates', async () => {
    const store = useNotesListStore()
    store.createdFrom = '2026-03-14'
    store.createdTo = '2026-03-14'

    await store.fetch()

    // `YYYY-MM-DD`, no time and no zone — the endpoint binds `DateOnly` and 400s
    // on a timestamp. Both bounds are inclusive, so an equal pair is a usable
    // one-day window rather than the empty range instants would give.
    expect(lastParams()).toMatchObject({ createdFrom: '2026-03-14', createdTo: '2026-03-14' })
  })
})

describe('useNotesListStore filter state', () => {
  it('is inactive at the defaults', () => {
    const store = useNotesListStore()
    expect(store.hasActiveFilters).toBe(false)
  })

  it('counts an owner as an active filter', () => {
    const store = useNotesListStore()
    store.owner = { kind: 'task', id: 't1' }
    expect(store.hasActiveFilters).toBe(true)
  })

  it('reset clears everything and returns to page one', async () => {
    // The response echoes the page size, and the store adopts it — the server is
    // truth about the page it actually served, as in every other list store. A
    // mock that echoed 20 here would be testing the mock.
    getMock.mockResolvedValue(page({ page: 3, pageSize: 50, totalCount: 100, totalPages: 5 }))
    const store = useNotesListStore()
    await store.setPage({ pageNumber: 3, pageSize: 50 })

    getMock.mockResolvedValue(page({ page: 1, pageSize: 50 }))
    store.search = 'withdrew'
    store.authorUserId = 'u-me'
    store.owner = { kind: 'partner', id: 'p1' }
    store.createdFrom = '2026-01-01'
    store.createdTo = '2026-12-31'

    await store.resetFilters()

    expect(store.hasActiveFilters).toBe(false)
    // Page size SURVIVES a filter reset — it is a display preference, not a
    // filter, and yanking someone back to ten rows is not what Clear means.
    expect(lastParams()).toEqual({ pageNumber: 1, pageSize: 50 })
  })
})

describe('useNotesListStore.retract', () => {
  it('deletes and reloads with the filters intact', async () => {
    const store = useNotesListStore()
    store.owner = { kind: 'partner', id: 'p1' }
    store.search = 'withdrew'
    await store.fetch()

    getMock.mockResolvedValue(page({ page: 3, totalCount: 60, totalPages: 3 }))
    await store.setPage({ pageNumber: 3, pageSize: 20 })

    const res = await store.retract('n1')

    expect(res.isSuccess).toBe(true)
    expect(delMock).toHaveBeenCalledWith('/api/notes/n1')
    // Reload, NOT applyFilters: a retraction from page three should leave the
    // caller on page three, one note lighter — not drag them back to page one.
    expect(lastParams()).toMatchObject({
      pageNumber: 3,
      partnerIds: ['p1'],
      search: 'withdrew',
    })
  })

  it('reports the failure and leaves the feed alone', async () => {
    const store = useNotesListStore()
    await store.fetch()
    const callsBefore = getMock.mock.calls.length

    delMock.mockRejectedValue(new Error('Only the author may retract a note.'))
    const res = await store.retract('n1')

    // `toMatchObject` rather than `res.error`: StoreResult is a union and
    // `error` lives only on the failure branch, so reaching for it directly
    // does not typecheck without narrowing first.
    expect(res).toMatchObject({ isSuccess: false, error: 'Only the author may retract a note.' })
    // No reload on failure — nothing changed server-side, so refetching would
    // only make the caller's page flicker.
    expect(getMock.mock.calls.length).toBe(callsBefore)
    expect(store.saving).toBe(false)
  })
})

describe('useNotesListStore.create', () => {
  function lastBody(): Record<string, unknown> {
    return postMock.mock.calls.at(-1)![1] as Record<string, unknown>
  }

  it('sets exactly one owner id and nulls the other four', async () => {
    const store = useNotesListStore()

    for (const [kind, field] of [
      ['partner', 'partnerId'],
      ['campaign', 'campaignId'],
      ['project', 'projectId'],
      ['contact', 'contactId'],
      ['task', 'taskId'],
    ] as const) {
      await store.create('called, no answer', { kind, id: `${kind}-1` })

      const b = lastBody()
      expect(b[field]).toBe(`${kind}-1`)
      // All five are sent, four of them null — the write model types them as
      // required so one cannot be forgotten and two cannot be sent.
      for (const other of ['partnerId', 'campaignId', 'projectId', 'contactId', 'taskId']) {
        if (other !== field) expect(b[other]).toBeNull()
      }
    }
  })

  it('trims the body, and sends no author', async () => {
    const store = useNotesListStore()
    await store.create('  spoke to the director  ', { kind: 'partner', id: 'p1' })

    expect(postMock).toHaveBeenCalledWith('/api/notes', expect.objectContaining({
      body: 'spoke to the director',
    }))
    // The author comes from the token. An extra key would be ignored by the
    // server rather than refused, so only an explicit absence check catches it
    // coming back. Same guard as the panel store's.
    expect(lastBody()).not.toHaveProperty('authorUserId')
  })

  it('reloads with the filters and the page intact', async () => {
    const store = useNotesListStore()
    store.owner = { kind: 'partner', id: 'p1' }
    store.search = 'withdrew'
    getMock.mockResolvedValue(page({ page: 3, totalCount: 60, totalPages: 12 }))
    await store.setPage({ pageNumber: 3, pageSize: 5 })

    await store.create('another one', { kind: 'task', id: 't1' })

    // NOT applyFilters: writing from page three should leave the caller there.
    // The note may fall outside the filters and not appear — the toast confirms
    // the write, and widening someone's filters silently would surprise more.
    expect(lastParams()).toMatchObject({
      pageNumber: 3,
      partnerIds: ['p1'],
      search: 'withdrew',
    })
  })

  it('reports the failure and does not reload', async () => {
    const store = useNotesListStore()
    await store.fetch()
    const callsBefore = getMock.mock.calls.length

    postMock.mockRejectedValue(new Error('Body must not be empty.'))
    const res = await store.create('x', { kind: 'partner', id: 'p1' })

    expect(res).toMatchObject({ isSuccess: false, error: 'Body must not be empty.' })
    // Nothing changed server-side, so refetching would only flicker the page —
    // and the modal keeps its draft.
    expect(getMock.mock.calls.length).toBe(callsBefore)
    expect(store.saving).toBe(false)
  })
})


describe('useNotesListStore.fetchStatistics', () => {
  it('requests the statistics route with NO params argument', async () => {
    const store = useNotesListStore()

    await store.fetchStatistics()

    expect(statsCalls()).toEqual([[STATS_ROUTE]])
  })

  it('sends no params even with every filter set', async () => {
    const store = useNotesListStore()
    store.search = 'visita'
    store.authorUserId = 'u-1'
    store.owner = { kind: 'partner', id: 'p-1' }
    store.createdFrom = '2026-01-01'
    store.createdTo = '2026-12-31'
    await store.setPage({ pageNumber: 3, pageSize: 20 })

    await store.fetchStatistics()

    expect(statsCalls()).toEqual([[STATS_ROUTE]])
  })

  it('stores the payload exactly as received', async () => {
    const store = useNotesListStore()

    await store.fetchStatistics()

    expect(store.statistics).toEqual(statistics())
    expect(store.statisticsError).toBeNull()
    expect(store.statisticsLoading).toBe(false)
  })

  it('keeps the five owner kinds summing to total', async () => {
    const store = useNotesListStore()

    await store.fetchStatistics()
    const s = store.statistics!

    expect(s.byOwnerKind).toHaveLength(5)
    expect(s.byOwnerKind.map((b) => b.id)).toEqual([
      'Partner', 'Campaign', 'Project', 'Contact', 'Task',
    ])
    // The server derives `total` FROM this partition, so the invariant holds by
    // construction rather than by two queries agreeing. Five members, not the
    // four tasks publishes: a note can be written against a task.
    expect(s.byOwnerKind.reduce((n, b) => n + b.count, 0)).toBe(s.total)
  })

  it('seeds a zero owner kind rather than dropping it', async () => {
    getMock.mockImplementation((url: string) =>
      Promise.resolve(
        url === STATS_ROUTE
          ? {
              ...statistics(),
              total: 1190,
              byOwnerKind: statistics().byOwnerKind.map((b) =>
                b.id === 'Task' ? { ...b, count: 0 } : b,
              ),
            }
          : page(),
      ),
    )
    const store = useNotesListStore()

    await store.fetchStatistics()

    const task = store.statistics!.byOwnerKind.find((b) => b.id === 'Task')
    expect(task).toBeDefined()
    expect(task!.count).toBe(0)
  })

  it('stores retracted as published, unrelated to total', async () => {
    const store = useNotesListStore()

    await store.fetchStatistics()
    const s = store.statistics!

    // Deliberately NOT asserting `total + retracted`, `retracted <= total`, or a
    // share: retracted counts rows OUTSIDE the population `total` describes, so
    // every one of those relations would encode the misreading this test exists
    // to prevent. What holds is that the number arrives unchanged.
    expect(s.retracted).toBe(37)
    expect(s.byOwnerKind.reduce((n, b) => n + b.count, 0)).toBe(s.total)
  })

  it('hits the network on every call — no cache, no params-key dedupe', async () => {
    const store = useNotesListStore()

    await store.fetchStatistics()
    await store.fetchStatistics()

    expect(statsCalls()).toHaveLength(2)
  })

  it('keeps the previous figures when a refetch fails', async () => {
    const store = useNotesListStore()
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

describe('useNotesListStore statistics isolation', () => {
  it('is not refetched by list operations', async () => {
    const store = useNotesListStore()
    await store.fetchStatistics()

    store.search = 'visita'
    await store.applyFilters()
    await store.setPage({ pageNumber: 2, pageSize: 5 })
    await store.resetFilters()
    await store.fetch()

    expect(statsCalls()).toHaveLength(1)
  })
})

/**
 * The phone feed's Load more: the next page APPENDED under the notes already
 * read, with the filters still applied.
 */
describe('useNotesListStore.loadMore', () => {
  const row = (id: string) => ({ id, body: id })

  it('appends the next page, keeping the filters', async () => {
    const store = useNotesListStore()
    store.search = 'pump'
    getMock.mockResolvedValueOnce(page({ items: [row('a')], page: 1, totalCount: 2, totalPages: 2 }))
    await store.fetch()
    getMock.mockResolvedValueOnce(page({ items: [row('b')], page: 2, totalCount: 2, totalPages: 2 }))

    expect(store.hasMore).toBe(true)
    await store.loadMore()

    expect(store.items.map((n) => n.id)).toEqual(['a', 'b'])
    expect(store.pageNumber).toBe(2)
    expect(store.hasMore).toBe(false)
    expect(getMock).toHaveBeenLastCalledWith(ROUTE, expect.objectContaining({ pageNumber: 2, search: 'pump' }))
  })

  it('does nothing on the last page', async () => {
    const store = useNotesListStore()
    getMock.mockResolvedValueOnce(page({ items: [row('a')], page: 1, totalCount: 1, totalPages: 1 }))
    await store.fetch()
    getMock.mockClear()

    await store.loadMore()

    expect(getMock).not.toHaveBeenCalled()
  })

  it('keeps the notes and the page when it fails', async () => {
    const store = useNotesListStore()
    getMock.mockResolvedValueOnce(page({ items: [row('a')], page: 1, totalCount: 2, totalPages: 2 }))
    await store.fetch()
    getMock.mockRejectedValueOnce(new Error('boom'))

    await store.loadMore()

    expect(store.items.map((n) => n.id)).toEqual(['a'])
    expect(store.pageNumber).toBe(1)
    expect(store.loadingMore).toBe(false)
  })
})
