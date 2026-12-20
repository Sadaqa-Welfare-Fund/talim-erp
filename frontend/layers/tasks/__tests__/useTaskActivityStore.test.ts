import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { useTaskActivityStore } from '~~/layers/tasks/stores/useTaskActivityStore'

function page(overrides: Record<string, unknown> = {}) {
  return { items: [], page: 1, pageSize: 5, totalCount: 0, totalPages: 0, ...overrides }
}
function entry(id: string, action = 'Created') {
  return { id, action, description: `${action} the task`, occurredOnUtc: '2026-07-27T23:34:20Z', createdBy: null }
}
function lastCall(): [string, Record<string, unknown>] {
  return getMock.mock.calls.at(-1) as [string, Record<string, unknown>]
}

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  getMock.mockResolvedValue(page())
})

describe('useTaskActivityStore.loadFor', () => {
  it('requests the first page at the fixed size', async () => {
    const store = useTaskActivityStore()
    await store.loadFor('t1')
    expect(lastCall()).toEqual(['/api/tasks/t1/activity', { pageNumber: 1, pageSize: 5 }])
  })

  it('is not user-configurable in size', async () => {
    const store = useTaskActivityStore()
    expect(store.pageSize).toBe(5)
  })

  it('adopts the returned page', async () => {
    getMock.mockResolvedValue(page({ items: [entry('a'), entry('b', 'Blocked')], totalCount: 2, totalPages: 1 }))
    const store = useTaskActivityStore()

    await store.loadFor('t1')

    expect(store.items).toHaveLength(2)
    expect(store.totalCount).toBe(2)
    expect(store.loading).toBe(false)
  })

  it('replaces rather than accumulates when switching tasks', async () => {
    const store = useTaskActivityStore()
    getMock.mockResolvedValue(page({ items: [entry('a')], totalCount: 1, totalPages: 1 }))
    await store.loadFor('t1')

    getMock.mockResolvedValue(page({ items: [entry('z')], totalCount: 1, totalPages: 1 }))
    await store.loadFor('t2')

    expect(store.items.map((i) => i.id)).toEqual(['z'])
    expect(lastCall()[0]).toBe('/api/tasks/t2/activity')
  })

  it('returns to the first page when switching tasks', async () => {
    const store = useTaskActivityStore()
    await store.loadFor('t1')
    getMock.mockResolvedValue(page({ page: 3 }))
    await store.setPage({ page: 2 })
    expect(store.pageNumber).toBe(3)

    getMock.mockResolvedValue(page())
    await store.loadFor('t2')

    expect(lastCall()[1]).toMatchObject({ pageNumber: 1 })
  })

  it('shows an empty page for a task that does not exist', async () => {
    // The endpoint answers 200-with-empty rather than 404 — the log is a
    // separate aggregate with no foreign key. Nothing here can tell "no
    // activity" from "no such task", and the panel shows one empty state.
    const store = useTaskActivityStore()
    await store.loadFor('does-not-exist')
    expect(store.items).toEqual([])
    expect(store.totalCount).toBe(0)
  })
})

describe('useTaskActivityStore.setPage', () => {
  it('translates the paginator zero-based page to the API one-based page', async () => {
    const store = useTaskActivityStore()
    await store.loadFor('t1')

    await store.setPage({ page: 2 })

    expect(lastCall()[1]).toMatchObject({ pageNumber: 3, pageSize: 5 })
  })

  it('does nothing before a task is loaded', async () => {
    const store = useTaskActivityStore()
    await store.setPage({ page: 1 })
    expect(getMock).not.toHaveBeenCalled()
  })
})

describe('useTaskActivityStore failure handling', () => {
  it('keeps the entries on screen when a page change fails', async () => {
    getMock.mockResolvedValue(page({ items: [entry('a')], totalCount: 1, totalPages: 1 }))
    const store = useTaskActivityStore()
    await store.loadFor('t1')

    getMock.mockRejectedValue(new Error('Network down'))
    await store.setPage({ page: 1 })

    expect(store.items).toHaveLength(1)
    expect(store.loading).toBe(false)
  })
})
