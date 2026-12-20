import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
const putMock = vi.hoisted(() => vi.fn())
const delMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, put: putMock, del: delMock, post: postMock }))

import { useDocumentsListStore } from '~~/layers/documents/stores/useDocumentsListStore'

const ROUTE = '/api/documents'
const STATS_ROUTE = '/api/documents/statistics'

/** Every owner array the endpoint accepts — what must NEVER be sent together. */
const OWNER_PARAMS = ['partnerIds', 'campaignIds', 'projectIds', 'contactIds', 'taskIds'] as const

function page(overrides: Record<string, unknown> = {}) {
  return { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0, ...overrides }
}
/**
 * Two scalars of different natures beside one another: `deleted` counts rows
 * OUTSIDE `total` (and outside the bytes), while `totalSizeBytes` is a SUM in a
 * unit that is not documents at all. Only the five owner kinds sum to `total`.
 */
function statistics() {
  return {
    total: 3120,
    deleted: 84,
    totalSizeBytes: 8419234567,
    byType: [
      { id: 'dt-contract', name: 'Contract', count: 1800 },
      { id: 'dt-report', name: 'Report', count: 1320 },
    ],
    byContentType: [
      { id: 'application/pdf', name: 'application/pdf', count: 2100 },
      { id: 'image/png', name: 'image/png', count: 620 },
      { id: 'text/csv', name: 'text/csv', count: 400 },
    ],
    byOwnerKind: [
      { id: 'Partner', name: 'Partner', count: 2000 },
      { id: 'Campaign', name: 'Campaign', count: 400 },
      { id: 'Project', name: 'Project', count: 600 },
      { id: 'Contact', name: 'Contact', count: 100 },
      { id: 'Task', name: 'Task', count: 20 },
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
  putMock.mockReset()
  delMock.mockReset()
  postMock.mockReset()
  // One mock, two endpoints — dispatched by URL so a test can tell them apart.
  getMock.mockImplementation((url: string) =>
    Promise.resolve(url === STATS_ROUTE ? statistics() : page()),
  )
  putMock.mockResolvedValue({ id: 'd1' })
  delMock.mockResolvedValue(undefined)
  postMock.mockResolvedValue({ id: 'd-new' })
})

describe('useDocumentsListStore owner filter', () => {
  it('sends exactly one owner array, whichever kind is chosen', async () => {
    const store = useDocumentsListStore()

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
      // filters ACROSS parameters, so two would WIDEN where the reader expects
      // narrowing. One owner in, one array out, and no path here sets a second.
      for (const other of OWNER_PARAMS.filter((x) => x !== param)) {
        expect(p).not.toHaveProperty(other)
      }
    }
  })

  it('leaves no owner filter behind when the kind changes', async () => {
    const store = useDocumentsListStore()

    store.owner = { kind: 'partner', id: 'p1' }
    await store.fetch()
    expect(lastParams()).toHaveProperty('partnerIds')

    store.owner = { kind: 'task', id: 't1' }
    await store.fetch()

    // Params are rebuilt per request rather than amended.
    expect(lastParams()).toMatchObject({ taskIds: ['t1'] })
    expect(lastParams()).not.toHaveProperty('partnerIds')
  })
})

describe('useDocumentsListStore param building', () => {
  it('strips empties and sends only paging', async () => {
    const store = useDocumentsListStore()
    store.search = '   '
    store.documentTypeIds = []
    store.uploadedByUserId = null
    store.createdFrom = null
    store.createdTo = null

    await store.fetch()

    expect(getMock).toHaveBeenCalledWith(ROUTE, expect.anything())
    expect(lastParams()).toEqual({ pageNumber: 1, pageSize: 20 })
  })

  it('trims the search term', async () => {
    const store = useDocumentsListStore()
    store.search = '  signed mou  '
    await store.fetch()
    expect(lastParams()).toMatchObject({ search: 'signed mou' })
  })

  it('sends the single uploader as an array of one', async () => {
    const store = useDocumentsListStore()
    store.uploadedByUserId = 'u-me'
    await store.fetch()

    // `UserPicker` holds one id; the wire format is an array. The conversion
    // lives in the store rather than leaking a fake array into the control.
    expect(lastParams()).toMatchObject({ uploadedByUserIds: ['u-me'] })
  })

  it('sends document types as the array they already are', async () => {
    const store = useDocumentsListStore()
    store.documentTypeIds = ['t1', 't2']
    await store.fetch()
    expect(lastParams()).toMatchObject({ documentTypeIds: ['t1', 't2'] })
  })

  it('passes date bounds through as plain dates', async () => {
    const store = useDocumentsListStore()
    store.createdFrom = '2026-03-14'
    store.createdTo = '2026-03-14'

    await store.fetch()

    // `YYYY-MM-DD`, no time and no zone. Both bounds inclusive, so an equal pair
    // is a usable one-day query.
    expect(lastParams()).toMatchObject({ createdFrom: '2026-03-14', createdTo: '2026-03-14' })
  })

  it('resets every filter and returns to page one', async () => {
    const store = useDocumentsListStore()
    store.search = 'mou'
    store.documentTypeIds = ['t1']
    store.uploadedByUserId = 'u-me'
    store.owner = { kind: 'partner', id: 'p1' }
    store.createdFrom = '2026-01-01'
    store.createdTo = '2026-12-31'
    expect(store.hasActiveFilters).toBe(true)

    await store.resetFilters()

    expect(store.hasActiveFilters).toBe(false)
    expect(lastParams()).toEqual({ pageNumber: 1, pageSize: 20 })
  })
})

describe('useDocumentsListStore.update', () => {
  it('sends every field, including the ones that did not change', async () => {
    const store = useDocumentsListStore()

    await store.update('d1', {
      title: 'Signed MoU',
      documentTypeId: 'type-1',
      description: 'countersigned',
      tagIds: ['t-1'],
    })

    // The endpoint REPLACES them all; omitting the description clears it, as omitting tagIds clears the tags. A
    // partial-update shape would erase a description whenever a title was fixed.
    expect(putMock).toHaveBeenCalledWith('/api/documents/d1', {
      title: 'Signed MoU',
      documentTypeId: 'type-1',
      description: 'countersigned',
      tagIds: ['t-1'],
    })
  })

  it('clears the description with an explicit null', async () => {
    const store = useDocumentsListStore()
    await store.update('d1', { title: 'T', documentTypeId: 'type-1', description: null, tagIds: [] })
    expect((putMock.mock.calls.at(-1)![1] as Record<string, unknown>).description).toBeNull()
  })

  it('reloads with the filters and page intact', async () => {
    const store = useDocumentsListStore()
    store.owner = { kind: 'partner', id: 'p1' }
    store.search = 'mou'
    getMock.mockResolvedValue(page({ page: 3, totalCount: 60, totalPages: 3 }))
    await store.setPage({ pageNumber: 3, pageSize: 20 })

    await store.update('d1', { title: 'T', documentTypeId: 'type-1', description: null, tagIds: [] })

    // NOT applyFilters: editing from page three should leave the caller there.
    expect(lastParams()).toMatchObject({ pageNumber: 3, partnerIds: ['p1'], search: 'mou' })
  })

  it('reports the failure and does not reload', async () => {
    const store = useDocumentsListStore()
    await store.fetch()
    const before = getMock.mock.calls.length

    // 409 is reachable here and nowhere else in the app: two people editing one
    // row. It surfaces like any other refusal and the form keeps its draft.
    putMock.mockRejectedValue(new Error('The document was modified by someone else.'))
    const res = await store.update('d1', { title: 'T', documentTypeId: 'x', description: null, tagIds: [] })

    expect(res).toMatchObject({ isSuccess: false, error: 'The document was modified by someone else.' })
    expect(getMock.mock.calls.length).toBe(before)
    expect(store.saving).toBe(false)
  })
})

describe('useDocumentsListStore.remove', () => {
  it('deletes and reloads with the filters intact', async () => {
    const store = useDocumentsListStore()
    store.documentTypeIds = ['t1']
    await store.fetch()

    const res = await store.remove('d1')

    expect(res.isSuccess).toBe(true)
    expect(delMock).toHaveBeenCalledWith('/api/documents/d1')
    expect(lastParams()).toMatchObject({ documentTypeIds: ['t1'] })
  })

  it('reports the failure and leaves the list alone', async () => {
    const store = useDocumentsListStore()
    await store.fetch()
    const before = getMock.mock.calls.length

    delMock.mockRejectedValue(new Error('Document not found.'))
    const res = await store.remove('d1')

    expect(res).toMatchObject({ isSuccess: false })
    expect(getMock.mock.calls.length).toBe(before)
  })
})

describe('useDocumentsListStore.create', () => {
  function lastBody(): FormData {
    return postMock.mock.calls.at(-1)![1] as FormData
  }
  const aFile = () => new File(['bytes'], 'mou.pdf', { type: 'application/pdf' })

  const base = {
    title: 'Signed MoU',
    documentTypeId: 'type-1',
    description: 'countersigned',
  }

  it('sends multipart, not JSON', async () => {
    const store = useDocumentsListStore()
    await store.create({ ...base, file: aFile(), owner: { kind: 'partner', id: 'p1' } })

    // A FormData body is what makes `useApi` skip its JSON content-type, so the
    // browser sets `multipart/form-data` with a boundary. Anything else here
    // would be silently rejected by the endpoint.
    expect(postMock).toHaveBeenCalledWith('/api/documents', expect.any(FormData))
  })

  it('carries every field the endpoint expects', async () => {
    const store = useDocumentsListStore()
    await store.create({ ...base, file: aFile(), owner: { kind: 'partner', id: 'p1' } })

    const b = lastBody()
    expect((b.get('file') as File).name).toBe('mou.pdf')
    expect(b.get('title')).toBe('Signed MoU')
    expect(b.get('documentTypeId')).toBe('type-1')
    expect(b.get('description')).toBe('countersigned')
  })

  it('never sends an uploader field — the backend reads it from the token', async () => {
    const store = useDocumentsListStore()
    await store.create({ ...base, file: aFile(), owner: { kind: 'partner', id: 'p1' } })

    for (const k of ['uploadedBy', 'uploadedByUserId', 'authorUserId', 'userId']) {
      expect(lastBody().get(k)).toBeNull()
    }
  })

  it('sets exactly one owner field, whichever kind, in the SINGULAR form', async () => {
    const store = useDocumentsListStore()
    const fields = ['partnerId', 'campaignId', 'projectId', 'contactId', 'taskId']

    for (const [kind, field] of [
      ['partner', 'partnerId'],
      ['campaign', 'campaignId'],
      ['project', 'projectId'],
      ['contact', 'contactId'],
      ['task', 'taskId'],
    ] as const) {
      await store.create({ ...base, file: aFile(), owner: { kind, id: `${kind}-1` } })

      const b = lastBody()
      expect(b.get(field)).toBe(`${kind}-1`)
      // Zero owners is a 400 and so is two. Taking one `{ kind, id }` makes both
      // unreachable. Note the SINGULAR names — the query filter uses plurals,
      // and the two are close enough to swap by accident.
      for (const other of fields.filter((f) => f !== field)) {
        expect(b.get(other)).toBeNull()
      }
    }
  })

  it('omits an empty description rather than sending a blank string', async () => {
    const store = useDocumentsListStore()
    await store.create({
      ...base,
      description: null,
      file: aFile(),
      owner: { kind: 'task', id: 't1' },
    })

    // The API models absence as null; a blank string would store one.
    expect(lastBody().get('description')).toBeNull()
  })

  it('reloads with the filters and page intact', async () => {
    const store = useDocumentsListStore()
    store.search = 'mou'
    getMock.mockResolvedValue(page({ page: 2, totalCount: 40, totalPages: 2 }))
    await store.setPage({ pageNumber: 2, pageSize: 20 })

    await store.create({ ...base, file: aFile(), owner: { kind: 'partner', id: 'p1' } })

    expect(lastParams()).toMatchObject({ pageNumber: 2, search: 'mou' })
  })

  it('reports the failure and does not reload', async () => {
    const store = useDocumentsListStore()
    await store.fetch()
    const before = getMock.mock.calls.length

    // The likeliest rejection: bytes that are not the format the name claimed.
    // The dialog keeps every field, the file included.
    postMock.mockRejectedValue(new Error('The file is not a recognised format.'))
    const res = await store.create({ ...base, file: aFile(), owner: { kind: 'partner', id: 'p1' } })

    expect(res).toMatchObject({ isSuccess: false, error: 'The file is not a recognised format.' })
    expect(getMock.mock.calls.length).toBe(before)
    expect(store.saving).toBe(false)
  })
})


describe('useDocumentsListStore.fetchStatistics', () => {
  it('requests the statistics route with NO params argument', async () => {
    const store = useDocumentsListStore()

    await store.fetchStatistics()

    expect(statsCalls()).toEqual([[STATS_ROUTE]])
  })

  it('sends no params even with every filter set', async () => {
    const store = useDocumentsListStore()
    store.search = 'contrato'
    store.documentTypeIds = ['dt-contract']
    store.uploadedByUserId = 'u-1'
    store.owner = { kind: 'partner', id: 'p-1' }
    store.createdFrom = '2026-01-01'
    store.createdTo = '2026-12-31'
    await store.setPage({ pageNumber: 3, pageSize: 50 })

    await store.fetchStatistics()

    expect(statsCalls()).toEqual([[STATS_ROUTE]])
  })

  it('stores the payload exactly as received', async () => {
    const store = useDocumentsListStore()

    await store.fetchStatistics()

    expect(store.statistics).toEqual(statistics())
    expect(store.statisticsError).toBeNull()
    expect(store.statisticsLoading).toBe(false)
  })

  it('keeps the five owner kinds summing to total', async () => {
    const store = useDocumentsListStore()

    await store.fetchStatistics()
    const s = store.statistics!

    expect(s.byOwnerKind).toHaveLength(5)
    expect(s.byOwnerKind.map((b) => b.id)).toEqual([
      'Partner', 'Campaign', 'Project', 'Contact', 'Task',
    ])
    expect(s.byOwnerKind.reduce((n, b) => n + b.count, 0)).toBe(s.total)
  })

  it('seeds a zero owner kind rather than dropping it', async () => {
    getMock.mockImplementation((url: string) =>
      Promise.resolve(
        url === STATS_ROUTE
          ? {
              ...statistics(),
              total: 3100,
              byOwnerKind: statistics().byOwnerKind.map((b) =>
                b.id === 'Task' ? { ...b, count: 0 } : b,
              ),
            }
          : page(),
      ),
    )
    const store = useDocumentsListStore()

    await store.fetchStatistics()

    const task = store.statistics!.byOwnerKind.find((b) => b.id === 'Task')
    expect(task).toBeDefined()
    expect(task!.count).toBe(0)
  })

  it('stores deleted and the byte sum as published, related to nothing', async () => {
    const store = useDocumentsListStore()

    await store.fetchStatistics()
    const s = store.statistics!

    // Deliberately NOT asserting `total + deleted`, `deleted <= total`, or any
    // relation between `totalSizeBytes` and a count: deleted rows sit outside
    // the population `total` describes AND contribute no bytes, and the sum is
    // in a unit that is not documents. Every one of those relations would encode
    // the misreading these assertions exist to prevent.
    expect(s.deleted).toBe(84)
    expect(s.totalSizeBytes).toBe(8419234567)
    // Well past int32: the field is int64 on the wire and must survive intact.
    expect(s.totalSizeBytes).toBeGreaterThan(2 ** 31)
    expect(Number.isSafeInteger(s.totalSizeBytes)).toBe(true)
  })

  it('keeps a media type as both id and name, unmapped and untouched', async () => {
    const store = useDocumentsListStore()

    await store.fetchStatistics()
    const bucket = store.statistics!.byContentType[0]!

    // The axis is bounded in code but curated by nobody, so it arrives open:
    // raw media types, no seeded zeros, and the id doubling as the label.
    expect(bucket.id).toBe(bucket.name)
    expect(bucket.id).toBe('application/pdf')
  })

  it('hits the network on every call — no cache, no params-key dedupe', async () => {
    const store = useDocumentsListStore()

    await store.fetchStatistics()
    await store.fetchStatistics()

    expect(statsCalls()).toHaveLength(2)
  })

  it('keeps the previous figures when a refetch fails', async () => {
    const store = useDocumentsListStore()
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

describe('useDocumentsListStore statistics isolation', () => {
  it('is not refetched by list operations', async () => {
    const store = useDocumentsListStore()
    await store.fetchStatistics()

    store.search = 'contrato'
    await store.applyFilters()
    await store.setPage({ pageNumber: 2, pageSize: 20 })
    await store.resetFilters()
    await store.fetch()

    expect(statsCalls()).toHaveLength(1)
  })
})

/**
 * The phone list's Load more: the next page appended under the documents
 * already read, with the filters still applied.
 */
describe('useDocumentsListStore.loadMore', () => {
  const row = (id: string) => ({ id, title: id })

  it('appends the next page, keeping the filters', async () => {
    const store = useDocumentsListStore()
    store.search = 'mou'
    getMock.mockResolvedValueOnce(page({ items: [row('a')], page: 1, totalCount: 2, totalPages: 2 }))
    await store.fetch()
    getMock.mockResolvedValueOnce(page({ items: [row('b')], page: 2, totalCount: 2, totalPages: 2 }))

    expect(store.hasMore).toBe(true)
    await store.loadMore()

    expect(store.items.map((d) => d.id)).toEqual(['a', 'b'])
    expect(store.pageNumber).toBe(2)
    expect(store.hasMore).toBe(false)
    expect(getMock).toHaveBeenLastCalledWith(ROUTE, expect.objectContaining({ pageNumber: 2, search: 'mou' }))
  })

  it('does nothing on the last page', async () => {
    const store = useDocumentsListStore()
    getMock.mockResolvedValueOnce(page({ items: [row('a')], page: 1, totalCount: 1, totalPages: 1 }))
    await store.fetch()
    getMock.mockClear()

    await store.loadMore()

    expect(getMock).not.toHaveBeenCalled()
  })

  it('keeps the documents and the page when it fails', async () => {
    const store = useDocumentsListStore()
    getMock.mockResolvedValueOnce(page({ items: [row('a')], page: 1, totalCount: 2, totalPages: 2 }))
    await store.fetch()
    getMock.mockRejectedValueOnce(new Error('boom'))

    await store.loadMore()

    expect(store.items.map((d) => d.id)).toEqual(['a'])
    expect(store.pageNumber).toBe(1)
    expect(store.loadingMore).toBe(false)
  })
})
