import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { useTasksPanelStore } from '~~/layers/tasks/stores/useTasksPanelStore'

const ROUTE = '/api/tasks'

function page(overrides: Record<string, unknown> = {}) {
  return { items: [], page: 1, pageSize: 5, totalCount: 0, totalPages: 0, ...overrides }
}
function lastParams(): Record<string, unknown> {
  return getMock.mock.calls.at(-1)![1] as Record<string, unknown>
}
/** A promise resolving only when `release()` is called — for the ordering test. */
function deferred<T>() {
  let release!: (value: T) => void
  const promise = new Promise<T>((r) => { release = r })
  return { promise, release }
}

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  getMock.mockResolvedValue(page())
})

describe('useTasksPanelStore.loadForProject', () => {
  it('scopes by project alone — never by assignee', async () => {
    // THE regression this store exists to prevent. Sharing `useTasksListStore`
    // would send `assigneeUserIds: [caller]` from its `scope: 'mine'` default,
    // showing only the caller's own tasks with nothing on screen saying so.
    const store = useTasksPanelStore()

    await store.loadForProject('p1')

    expect(getMock).toHaveBeenCalledWith(ROUTE, {
      projectIds: ['p1'],
      pageNumber: 1,
      pageSize: 5,
    })
    expect(lastParams()).not.toHaveProperty('assigneeUserIds')
  })

  it('starts with no status restriction', async () => {
    const store = useTasksPanelStore()
    await store.loadForProject('p1')
    expect(lastParams()).not.toHaveProperty('status')
    expect(store.hasStatusFilter).toBe(false)
  })

  it('adopts the returned page', async () => {
    getMock.mockResolvedValue(page({
      items: [{ id: 't1', title: 'Review' }],
      totalCount: 1,
      totalPages: 1,
    }))
    const store = useTasksPanelStore()

    await store.loadForProject('p1')

    expect(store.items).toHaveLength(1)
    expect(store.totalCount).toBe(1)
    expect(store.loading).toBe(false)
  })

  it('resets page, items and project id when switching projects', async () => {
    const store = useTasksPanelStore()
    getMock.mockResolvedValue(page({ items: [{ id: 'a' }], page: 3, totalCount: 20, totalPages: 4 }))
    await store.loadForProject('p1')
    await store.setStatusFilter('InProgress')
    await store.setPage({ page: 2 })
    expect(store.query.pageNumber).toBe(3)

    getMock.mockResolvedValue(page({ items: [{ id: 'z' }], totalCount: 1, totalPages: 1 }))
    await store.loadForProject('p2')

    expect(lastParams()).toEqual({ projectIds: ['p2'], pageNumber: 1, pageSize: 5 })
    expect(store.items.map((i) => i.id)).toEqual(['z'])
  })
})

describe('useTasksPanelStore.loadForCampaign', () => {
  it('scopes by campaign alone — no assignee, no project', async () => {
    const store = useTasksPanelStore()

    await store.loadForCampaign('c1')

    expect(getMock).toHaveBeenCalledWith(ROUTE, {
      campaignIds: ['c1'],
      pageNumber: 1,
      pageSize: 5,
    })
    expect(lastParams()).not.toHaveProperty('assigneeUserIds')
    expect(lastParams()).not.toHaveProperty('projectIds')
  })

  it('does not leak the previous owner kind when switching', async () => {
    // The query is REBUILT from `emptyQuery()` rather than mutated, which is
    // what keeps a project filter from surviving into a campaign roster.
    const store = useTasksPanelStore()
    await store.loadForProject('p1')
    await store.setStatusFilter('InProgress')

    await store.loadForCampaign('c1')

    expect(lastParams()).toEqual({ campaignIds: ['c1'], pageNumber: 1, pageSize: 5 })
  })

  it('drops a campaign filter when switching back to a project', async () => {
    const store = useTasksPanelStore()
    await store.loadForCampaign('c1')

    await store.loadForProject('p1')

    expect(lastParams()).not.toHaveProperty('campaignIds')
    expect(lastParams()).toMatchObject({ projectIds: ['p1'] })
  })

  it('keeps the campaign filter across paging and status changes', async () => {
    const store = useTasksPanelStore()
    await store.loadForCampaign('c1')

    await store.setStatusFilter('Pending')
    expect(lastParams()).toMatchObject({ campaignIds: ['c1'], status: 'Pending' })

    await store.setPage({ page: 1 })
    expect(lastParams()).toMatchObject({ campaignIds: ['c1'], status: 'Pending', pageNumber: 2 })
  })
})

describe('useTasksPanelStore.loadForContact', () => {
  it('scopes by contact alone — no assignee, no other owner', async () => {
    const store = useTasksPanelStore()

    await store.loadForContact('ct1')

    expect(getMock).toHaveBeenCalledWith(ROUTE, {
      contactIds: ['ct1'],
      pageNumber: 1,
      pageSize: 5,
    })
    expect(lastParams()).not.toHaveProperty('assigneeUserIds')
    expect(lastParams()).not.toHaveProperty('projectIds')
    expect(lastParams()).not.toHaveProperty('campaignIds')
  })

  it('drops the contact filter when switching to another owner kind', async () => {
    const store = useTasksPanelStore()
    await store.loadForContact('ct1')

    await store.loadForCampaign('c1')

    expect(lastParams()).not.toHaveProperty('contactIds')
    expect(lastParams()).toMatchObject({ campaignIds: ['c1'] })
  })

  it('survives a full cycle of owner kinds without accumulating filters', async () => {
    // Each loader rebuilds from `emptyQuery()`; mutating instead would leave
    // three owner filters stacked after this sequence.
    const store = useTasksPanelStore()
    await store.loadForProject('p1')
    await store.loadForCampaign('c1')
    await store.loadForContact('ct1')

    expect(lastParams()).toEqual({ contactIds: ['ct1'], pageNumber: 1, pageSize: 5 })
  })
})

describe('useTasksPanelStore.loadForPartner', () => {
  it('scopes by partner alone — no assignee, no other owner', async () => {
    const store = useTasksPanelStore()

    await store.loadForPartner('pt1')

    expect(getMock).toHaveBeenCalledWith(ROUTE, {
      partnerIds: ['pt1'],
      pageNumber: 1,
      pageSize: 5,
    })
    expect(lastParams()).not.toHaveProperty('assigneeUserIds')
  })

  it('leaves exactly one owner filter after a full four-owner cycle', async () => {
    // Every loader rebuilds from `emptyQuery()`. Mutating instead would leave
    // all four owner filters stacked by the end of this, and the roster would
    // silently return nothing.
    const store = useTasksPanelStore()
    await store.loadForProject('p1')
    await store.loadForCampaign('c1')
    await store.loadForContact('ct1')
    await store.loadForPartner('pt1')

    expect(lastParams()).toEqual({ partnerIds: ['pt1'], pageNumber: 1, pageSize: 5 })
  })

  it('keeps the partner filter across paging and status changes', async () => {
    const store = useTasksPanelStore()
    await store.loadForPartner('pt1')

    await store.setStatusFilter('InProgress')
    await store.setPage({ page: 1 })

    expect(lastParams()).toMatchObject({ partnerIds: ['pt1'], status: 'InProgress', pageNumber: 2 })
  })
})

describe('useTasksPanelStore.setStatusFilter', () => {
  it('sends the enum name', async () => {
    const store = useTasksPanelStore()
    await store.loadForProject('p1')

    await store.setStatusFilter('InProgress')

    expect(lastParams()).toMatchObject({ status: 'InProgress', projectIds: ['p1'] })
    expect(store.hasStatusFilter).toBe(true)
  })

  it('omits status entirely when cleared', async () => {
    // The endpoint 400s on an unparseable status rather than ignoring it, so an
    // unset filter must be absent, not present and empty.
    const store = useTasksPanelStore()
    await store.loadForProject('p1')
    await store.setStatusFilter('Completed')

    await store.setStatusFilter(undefined)

    expect(lastParams()).not.toHaveProperty('status')
    expect(store.hasStatusFilter).toBe(false)
  })

  it('returns to the first page from a deeper page', async () => {
    const store = useTasksPanelStore()
    getMock.mockResolvedValue(page({ page: 3, totalCount: 20, totalPages: 4 }))
    await store.loadForProject('p1')
    await store.setPage({ page: 2 })
    expect(store.query.pageNumber).toBe(3)

    getMock.mockResolvedValue(page())
    await store.setStatusFilter('Pending')

    // Page 3 of "Pending" addresses different rows than page 3 of everything.
    expect(lastParams()).toMatchObject({ pageNumber: 1, status: 'Pending' })
  })
})

describe('useTasksPanelStore.setPage', () => {
  it('translates the paginator zero-based page to the API one-based page', async () => {
    const store = useTasksPanelStore()
    await store.loadForProject('p1')

    await store.setPage({ page: 2 })

    expect(lastParams()).toMatchObject({ pageNumber: 3 })
  })

  it('preserves the status filter', async () => {
    const store = useTasksPanelStore()
    await store.loadForProject('p1')
    await store.setStatusFilter('InProgress')

    await store.setPage({ page: 1 })

    expect(lastParams()).toMatchObject({ status: 'InProgress', projectIds: ['p1'], pageNumber: 2 })
  })

  it('always sends the fixed page size, ignoring any rows in the event', async () => {
    // `setPage` never reads the event's `rows` — that omission is what makes an
    // arbitrary page size unreachable from the UI.
    const store = useTasksPanelStore()
    await store.loadForProject('p1')

    await store.setPage({ page: 1, rows: 999 } as { page: number })

    expect(lastParams()).toMatchObject({ pageSize: 5 })
  })
})

describe('useTasksPanelStore out-of-order responses', () => {
  it('discards a superseded response and keeps the newest page', async () => {
    const store = useTasksPanelStore()
    await store.loadForProject('p1')

    // Page 2 hangs; page 3 is issued after it and resolves first.
    const slow = deferred<ReturnType<typeof page>>()
    getMock.mockReturnValueOnce(slow.promise)
    const slowCall = store.setPage({ page: 1 })

    getMock.mockResolvedValueOnce(page({ items: [{ id: 'newest' }], page: 3, totalCount: 20, totalPages: 4 }))
    await store.setPage({ page: 2 })

    expect(store.items.map((i) => i.id)).toEqual(['newest'])
    expect(store.query.pageNumber).toBe(3)

    // The stale reply lands last and must not write — it carries `pageNumber`,
    // so accepting it would drag the paginator back to a page already left.
    slow.release(page({ items: [{ id: 'stale' }], page: 2, totalCount: 20, totalPages: 4 }))
    await slowCall

    expect(store.items.map((i) => i.id)).toEqual(['newest'])
    expect(store.query.pageNumber).toBe(3)
  })

  it('does not let a superseded response clear the newest request’s loading flag', async () => {
    const store = useTasksPanelStore()
    await store.loadForProject('p1')

    const slow = deferred<ReturnType<typeof page>>()
    const newest = deferred<ReturnType<typeof page>>()
    getMock.mockReturnValueOnce(slow.promise)
    const slowCall = store.setPage({ page: 1 })
    getMock.mockReturnValueOnce(newest.promise)
    const newestCall = store.setPage({ page: 2 })

    slow.release(page({ page: 2 }))
    await slowCall

    expect(store.loading).toBe(true)

    newest.release(page({ page: 3 }))
    await newestCall

    expect(store.loading).toBe(false)
  })
})

describe('useTasksPanelStore failure handling', () => {
  it('keeps the rows on screen when a page change fails', async () => {
    getMock.mockResolvedValue(page({ items: [{ id: 't1' }], totalCount: 1, totalPages: 1 }))
    const store = useTasksPanelStore()
    await store.loadForProject('p1')

    getMock.mockRejectedValue(new Error('Network down'))
    await store.setPage({ page: 1 })

    expect(store.items).toHaveLength(1)
    expect(store.loading).toBe(false)
  })
})
