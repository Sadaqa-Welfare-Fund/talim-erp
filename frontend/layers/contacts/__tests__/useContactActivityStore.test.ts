import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { useContactActivityStore } from '~~/layers/contacts/stores/useContactActivityStore'

const ROUTE = '/api/contacts/c1/activity'

function entry(id: string) {
  return {
    id,
    action: 'Deactivated',
    description: 'Contact deactivated.',
    occurredOnUtc: '2026-07-21T04:07:10.795254+00:00',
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
  getMock.mockImplementation((_route: string, params: { pageNumber: number }) =>
    Promise.resolve(page(['a'], params.pageNumber, 1)),
  )
})

describe('useContactActivityStore.loadFor', () => {
  it('requests page 1 at the fixed size of five', async () => {
    const store = useContactActivityStore()

    await store.loadFor('c1')

    expect(getMock).toHaveBeenCalledWith(ROUTE, { pageNumber: 1, pageSize: 5 })
    expect(store.items.map((i) => i.id)).toEqual(['a'])
  })

  it('replaces the entries held, so reopening cannot duplicate them', async () => {
    const store = useContactActivityStore()
    getMock.mockResolvedValueOnce(page(['a', 'b'], 1, 2))
    await store.loadFor('c1')
    expect(store.items).toHaveLength(2)

    getMock.mockResolvedValueOnce(page(['z'], 1, 1))
    await store.loadFor('c1')

    expect(store.items.map((i) => i.id)).toEqual(['z'])
  })

  it('returns to the first page when reopened from a later page', async () => {
    const store = useContactActivityStore()
    await store.loadFor('c1')
    await store.setPage({ page: 2 })
    expect(store.pageNumber).toBe(3)

    await store.loadFor('c1')

    expect(lastParams()).toMatchObject({ pageNumber: 1 })
  })
})

describe('useContactActivityStore.setPage', () => {
  it('translates the zero-based paginator page to the one-based API page', async () => {
    const store = useContactActivityStore()
    await store.loadFor('c1')

    await store.setPage({ page: 2 })

    expect(lastParams()).toMatchObject({ pageNumber: 3, pageSize: 5 })
  })

  it('makes no request before a contact has been loaded', async () => {
    const store = useContactActivityStore()

    await store.setPage({ page: 1 })

    expect(getMock).not.toHaveBeenCalled()
  })
})

describe('useContactActivityStore failure', () => {
  it('keeps the entries already shown when a page change fails', async () => {
    const store = useContactActivityStore()
    getMock.mockResolvedValueOnce(page(['a', 'b'], 1, 30))
    await store.loadFor('c1')

    getMock.mockRejectedValueOnce(new Error('boom'))
    await store.setPage({ page: 1 })

    expect(store.items.map((i) => i.id)).toEqual(['a', 'b'])
    expect(store.loading).toBe(false)
  })
})
