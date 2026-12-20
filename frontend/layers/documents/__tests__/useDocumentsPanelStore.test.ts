import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
const putMock = vi.hoisted(() => vi.fn())
const delMock = vi.hoisted(() => vi.fn())
// `put` is what `update` calls. Leaving it off did not fail loudly: `update`
// wraps the call, so `api.put` being undefined surfaced as a rejected
// StoreResult — a test asserting graceful failure would have passed against a
// hole in the mock rather than against the code.
mockNuxtImport('useApi', () => () => ({ get: getMock, post: postMock, put: putMock, del: delMock }))

import { useDocumentsPanelStore } from '~~/layers/documents/stores/useDocumentsPanelStore'

const OWNER_PARAMS = ['partnerIds', 'campaignIds', 'projectIds', 'contactIds', 'taskIds'] as const

function page(overrides: Record<string, unknown> = {}) {
  return { items: [], page: 1, pageSize: 5, totalCount: 0, totalPages: 0, ...overrides }
}
function lastParams(): Record<string, unknown> {
  return getMock.mock.calls.at(-1)![1] as Record<string, unknown>
}
/**
 * How many list requests have gone out.
 *
 * A reload assertion MUST compare this across the write. Reading `lastParams()`
 * alone proves nothing: the setup's own `loadForOwner` already left the owner's
 * params there, so the expectation passes whether or not the write reloaded.
 */
function listCalls(): number {
  return getMock.mock.calls.length
}

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  postMock.mockReset()
  putMock.mockReset()
  delMock.mockReset()
  getMock.mockResolvedValue(page())
  postMock.mockResolvedValue({ id: 'd-new' })
  putMock.mockResolvedValue({ id: 'd1', title: 'Signed MoU (final)' })
  delMock.mockResolvedValue(undefined)
})

describe('useDocumentsPanelStore scoping', () => {
  it('sends one owner filter and no other, for every kind', async () => {
    const store = useDocumentsPanelStore()

    for (const [kind, param] of [
      ['partner', 'partnerIds'],
      ['campaign', 'campaignIds'],
      ['project', 'projectIds'],
      ['contact', 'contactIds'],
      ['task', 'taskIds'],
    ] as const) {
      await store.loadForOwner(kind, `${kind}-1`)

      const p = lastParams()
      expect(p).toMatchObject({ [param]: [`${kind}-1`] })
      for (const other of OWNER_PARAMS.filter((x) => x !== param)) {
        expect(p).not.toHaveProperty(other)
      }
    }
  })

  it('rebuilds the query so a previous owner cannot survive a switch', async () => {
    const store = useDocumentsPanelStore()

    await store.loadForOwner('partner', 'p1')
    expect(lastParams()).toHaveProperty('partnerIds')

    await store.loadForOwner('task', 't1')

    // The query is rebuilt from empty rather than amended. Without that, a panel
    // switching between records — or between owner KINDS, since one store serves
    // all five — would accumulate filters and OR them together.
    expect(lastParams()).toMatchObject({ taskIds: ['t1'] })
    expect(lastParams()).not.toHaveProperty('partnerIds')
  })

  it('pages at five with no way to ask for another size', async () => {
    const store = useDocumentsPanelStore()
    await store.loadForOwner('task', 't1')
    expect(lastParams()).toMatchObject({ pageSize: 5, pageNumber: 1 })

    // The paginator is zero-based and reports `rows`, which is deliberately NOT
    // read — that omission is what makes an arbitrary page size unreachable.
    await store.setPage({ page: 2, rows: 50 } as { page: number, rows: number })
    expect(lastParams()).toMatchObject({ pageSize: 5, pageNumber: 3 })
  })

  it('discards a superseded response instead of letting it write', async () => {
    const store = useDocumentsPanelStore()

    let releaseFirst: (v: unknown) => void = () => {}
    const first = new Promise((r) => { releaseFirst = r })
    getMock.mockReturnValueOnce(first)
    getMock.mockResolvedValueOnce(page({ items: [{ id: 'second' }], totalCount: 1 }))

    const slow = store.loadForOwner('task', 't1')
    const fast = store.loadForOwner('task', 't2')
    await fast
    releaseFirst(page({ items: [{ id: 'first' }], totalCount: 99 }))
    await slow

    // The late reply carries a page number as well as rows, so admitting it would
    // drag the paginator back to a page the caller has already left.
    expect(store.items).toEqual([{ id: 'second' }])
    expect(store.totalCount).toBe(1)
    expect(store.loading).toBe(false)
  })
})

describe('useDocumentsPanelStore writes', () => {
  const aFile = () => new File(['bytes'], 'mou.pdf', { type: 'application/pdf' })
  const base = { title: 'Signed MoU', documentTypeId: 'type-1', description: null, tagIds: [] as string[] }

  it('forces the owner from the panel, not from the caller', async () => {
    const store = useDocumentsPanelStore()
    await store.loadForOwner('task', 't1')

    await store.create({ ...base, file: aFile() })

    const body = postMock.mock.calls.at(-1)![1] as FormData
    // SINGULAR on the write, plural on the query. The panel's locked banner and
    // the store's target cannot disagree, because the caller never supplies one.
    expect(body.get('taskId')).toBe('t1')
    for (const other of ['partnerId', 'campaignId', 'projectId', 'contactId']) {
      expect(body.get(other)).toBeNull()
    }
  })

  it('refuses to upload with no record loaded', async () => {
    const store = useDocumentsPanelStore()
    const res = await store.create({ ...base, file: aFile() })

    expect(res).toMatchObject({ isSuccess: false })
    expect(postMock).not.toHaveBeenCalled()
  })

  it('reloads the same record after an upload', async () => {
    const store = useDocumentsPanelStore()
    await store.loadForOwner('task', 't1')
    const before = listCalls()

    await store.create({ ...base, file: aFile() })

    expect(listCalls()).toBeGreaterThan(before)
    expect(lastParams()).toMatchObject({ taskIds: ['t1'], pageNumber: 1 })
  })

  it('reloads the same record after a delete', async () => {
    const store = useDocumentsPanelStore()
    await store.loadForOwner('partner', 'p1')
    const before = listCalls()

    const res = await store.remove('d1')

    expect(res.isSuccess).toBe(true)
    expect(delMock).toHaveBeenCalledWith('/api/documents/d1')
    expect(listCalls()).toBeGreaterThan(before)
    expect(lastParams()).toMatchObject({ partnerIds: ['p1'] })
  })

  it('sends the metadata to the document being edited', async () => {
    const store = useDocumentsPanelStore()
    await store.loadForOwner('partner', 'p1')

    await store.update('d1', { ...base, title: 'Signed MoU (final)' })

    // Metadata only: the file is not re-sent, so this is a JSON body rather
    // than the FormData an upload carries.
    expect(putMock).toHaveBeenCalledWith('/api/documents/d1', {
      title: 'Signed MoU (final)',
      documentTypeId: 'type-1',
      description: null,
      tagIds: [],
    })
  })

  it('reloads the same record after an edit', async () => {
    const store = useDocumentsPanelStore()
    await store.loadForOwner('partner', 'p1')

    const before = listCalls()
    const res = await store.update('d1', base)

    // The list is ordered and paged server-side, so the edited row may move.
    // Reloading the owner is what keeps the panel and the server agreeing —
    // the same reason `remove` reloads rather than splicing.
    expect(res.isSuccess).toBe(true)
    expect(listCalls()).toBeGreaterThan(before)
    expect(lastParams()).toMatchObject({ partnerIds: ['p1'] })
    expect(store.saving).toBe(false)
  })

  it('edits the record on screen even when the caller names another id', async () => {
    const store = useDocumentsPanelStore()
    await store.loadForOwner('task', 't1')

    const before = listCalls()
    await store.update('d-from-elsewhere', base)

    // The reload follows the PANEL's owner, not the document's — a panel must
    // never refill itself from a record it is not showing.
    expect(listCalls()).toBeGreaterThan(before)
    expect(lastParams()).toMatchObject({ taskIds: ['t1'] })
  })

  it('keeps the panel intact when an edit fails', async () => {
    const store = useDocumentsPanelStore()
    await store.loadForOwner('partner', 'p1')
    const before = getMock.mock.calls.length

    putMock.mockRejectedValue(new Error('Title must be 200 characters or fewer.'))
    const res = await store.update('d1', base)

    // No reload: nothing changed server-side, and the dialog keeps its fields.
    expect(res).toMatchObject({ isSuccess: false })
    expect(getMock.mock.calls.length).toBe(before)
    expect(store.saving).toBe(false)
  })

  it('keeps the panel intact when a write fails', async () => {
    const store = useDocumentsPanelStore()
    await store.loadForOwner('task', 't1')
    const before = getMock.mock.calls.length

    postMock.mockRejectedValue(new Error('The file is not a recognised format.'))
    const res = await store.create({ ...base, file: aFile() })

    expect(res).toMatchObject({ isSuccess: false })
    // No reload: nothing changed server-side, and the dialog keeps its fields.
    expect(getMock.mock.calls.length).toBe(before)
    expect(store.saving).toBe(false)
  })
})
