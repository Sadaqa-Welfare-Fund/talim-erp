import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { usePartnerActivityStore } from '~~/layers/partners/stores/usePartnerActivityStore'

const ROUTE = '/api/partners/p1/activity'

function entry(id: string) {
  return {
    id,
    action: 'Suspended',
    description: 'Partner suspended.',
    occurredOnUtc: '2026-07-20T23:42:21.328397+00:00',
    createdBy: null,
  }
}

function page(items: string[], pageNumber: number, totalCount: number) {
  return {
    items: items.map(entry),
    page: pageNumber,
    pageSize: 5,
    totalCount,
    totalPages: Math.ceil(totalCount / 5),
  }
}

function lastParams() {
  return getMock.mock.calls.at(-1)![1] as Record<string, unknown>
}

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  // The store treats the response as authoritative about which page it got, so
  // the mock echoes the requested page back rather than always claiming page 1.
  getMock.mockImplementation((_route: string, params: { pageNumber: number }) =>
    Promise.resolve(page(['a'], params.pageNumber, 1)),
  )
})

describe('usePartnerActivityStore.loadFor', () => {
  it('requests page 1 at the fixed size of five', async () => {
    const store = usePartnerActivityStore()

    await store.loadFor('p1')

    expect(getMock).toHaveBeenCalledWith(ROUTE, { pageNumber: 1, pageSize: 5 })
    expect(store.items.map((i) => i.id)).toEqual(['a'])
  })

  it('replaces the entries held, so reopening cannot duplicate them', async () => {
    const store = usePartnerActivityStore()
    getMock.mockResolvedValueOnce(page(['a', 'b'], 1, 2))
    await store.loadFor('p1')
    expect(store.items).toHaveLength(2)

    getMock.mockResolvedValueOnce(page(['z'], 1, 1))
    await store.loadFor('p1')

    expect(store.items.map((i) => i.id)).toEqual(['z'])
  })

  it('returns to the first page when reopened from a later page', async () => {
    const store = usePartnerActivityStore()
    await store.loadFor('p1')
    await store.setPage({ page: 2 })
    expect(store.pageNumber).toBe(3)

    await store.loadFor('p1')

    expect(lastParams()).toMatchObject({ pageNumber: 1 })
  })
})

describe('usePartnerActivityStore.setPage', () => {
  it('translates the zero-based paginator page to the one-based API page', async () => {
    const store = usePartnerActivityStore()
    await store.loadFor('p1')

    await store.setPage({ page: 2 })

    expect(lastParams()).toMatchObject({ pageNumber: 3, pageSize: 5 })
  })

  it('REPLACES the entries on screen rather than appending them', async () => {
    const store = usePartnerActivityStore()
    getMock.mockResolvedValueOnce(page(['a', 'b'], 1, 30))
    await store.loadFor('p1')

    getMock.mockResolvedValueOnce(page(['c'], 2, 30))
    await store.setPage({ page: 1 })

    // The superseded accumulating behaviour would have left three entries here.
    expect(store.items.map((i) => i.id)).toEqual(['c'])
  })

  it('reuses the partner it was loaded for, without being given it again', async () => {
    const store = usePartnerActivityStore()
    await store.loadFor('p1')

    await store.setPage({ page: 1 })

    expect(getMock).toHaveBeenLastCalledWith(ROUTE, expect.anything())
  })

  it('makes no request before a partner has been loaded', async () => {
    const store = usePartnerActivityStore()

    await store.setPage({ page: 1 })

    expect(getMock).not.toHaveBeenCalled()
  })
})

describe('usePartnerActivityStore failure', () => {
  it('keeps the entries already shown when a page change fails', async () => {
    const store = usePartnerActivityStore()
    getMock.mockResolvedValueOnce(page(['a', 'b'], 1, 30))
    await store.loadFor('p1')

    getMock.mockRejectedValueOnce(new Error('boom'))
    await store.setPage({ page: 1 })

    // A failed page change must not wipe what the user is reading.
    expect(store.items.map((i) => i.id)).toEqual(['a', 'b'])
    expect(store.loading).toBe(false)
  })

  it('degrades to an empty trail when the first load fails', async () => {
    const store = usePartnerActivityStore()
    getMock.mockRejectedValue(new Error('boom'))

    await store.loadFor('p1')

    expect(store.items).toEqual([])
    expect(store.totalCount).toBe(0)
  })
})
