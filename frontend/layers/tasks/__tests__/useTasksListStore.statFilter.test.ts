import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))
const myUserId = vi.hoisted(() => ({ value: 'u-me' as string | null }))
mockNuxtImport('useMyAccess', () => () => ({ id: myUserId }))

import { useTasksListStore } from '~~/layers/tasks/stores/useTasksListStore'

const page = () => ({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })
const lastParams = () => getMock.mock.calls.at(-1)![1] as Record<string, unknown>

/** The paging keys every request carries; the rest is the filter under test. */
function filters(): Record<string, unknown> {
  const { pageNumber: _p, pageSize: _s, ...rest } = lastParams()
  return rest
}

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  getMock.mockResolvedValue(page())
})

/**
 * A tile selects exactly what its figure counts. The figures are organisation-
 * wide over every status, so each tile widens the scope and clears the Open
 * default; every other filter would make the row count disagree with the tile.
 */
describe('useTasksListStore.applyStat', () => {
  it.each([
    ['all', {}],
    ['blocked', { blocked: true }],
    ['overdue', { overdueOnly: true }],
    ['Pending', { status: 'Pending' }],
    ['InProgress', { status: 'InProgress' }],
  ] as const)('%s sends only its own filter, over the whole organisation', async (key, expected) => {
    const store = useTasksListStore()

    await store.applyStat(key)

    expect(filters()).toEqual(expected)
  })

  it('clears every other filter and lands on page 1', async () => {
    const store = useTasksListStore()
    store.search = 'bank'
    store.priority = 'High'
    store.taskTypeIds = ['tt']
    store.tagIds = ['g1']
    store.dueFrom = '2026-11-01'
    store.dueTo = '2026-11-30'
    store.pageNumber = 3

    await store.applyStat('Pending')

    expect(lastParams()).toEqual({ pageNumber: 1, pageSize: 20, status: 'Pending' })
  })

  it('names the tile whose filter is in force, and none at the defaults', async () => {
    const store = useTasksListStore()
    expect(store.activeStat).toBeNull()

    await store.applyStat('overdue')
    expect(store.activeStat).toBe('overdue')

    await store.applyStat('all')
    expect(store.activeStat).toBe('all')
  })

  it('stops naming a tile once another filter is added', async () => {
    const store = useTasksListStore()
    await store.applyStat('Pending')

    store.priority = 'High'

    expect(store.activeStat).toBeNull()
  })

  it('resets to the defaults when the tile already in force is applied again', async () => {
    const store = useTasksListStore()
    await store.applyStat('blocked')

    await store.applyStat('blocked')

    expect(filters()).toEqual({ assigneeUserIds: ['u-me'], liveOnly: true })
    expect(store.activeStat).toBeNull()
  })
})
