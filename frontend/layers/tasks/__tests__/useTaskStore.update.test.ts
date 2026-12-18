import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const putMock = vi.hoisted(() => vi.fn())
const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, put: putMock }))

import { useTaskStore } from '~~/layers/tasks/stores/useTaskStore'
import type { TaskDetail, UpdateTaskPayload } from '~~/layers/tasks/types/task'

function payload(overrides: Partial<UpdateTaskPayload> = {}): UpdateTaskPayload {
  return {
    title: 'Renamed',
    dueAt: '2026-08-05T14:00:00.000Z',
    taskTypeId: 'tt1',
    assigneeUserId: 'u1',
    priority: 'High',
    description: null,
    partnerId: null,
    campaignId: null,
    projectId: 'p1',
    contactId: null,
    tagIds: ['g1'],
    ...overrides,
  }
}

beforeEach(() => {
  setActivePinia(createPinia())
  putMock.mockReset()
  getMock.mockReset()
})

describe('useTaskStore.update', () => {
  it('puts the full write shape to the task and adopts the response', async () => {
    const store = useTaskStore()
    store.current = { id: 't1', title: 'Old' } as unknown as TaskDetail
    putMock.mockResolvedValue({ id: 't1', title: 'Renamed' })

    const res = await store.update('t1', payload())

    expect(putMock).toHaveBeenCalledWith('/api/tasks/t1', payload())
    expect(res.isSuccess).toBe(true)
    expect(store.current?.title).toBe('Renamed')
    expect(store.loading).toBe(false)
  })

  it('keeps the task it holds and returns the reason when the server refuses', async () => {
    const store = useTaskStore()
    const held = { id: 't1', title: 'Old' }
    store.current = held as unknown as TaskDetail
    putMock.mockRejectedValue(new Error('Title is required'))

    const res = await store.update('t1', payload({ title: '' }))

    expect(res.isSuccess).toBe(false)
    expect(store.current).toStrictEqual(held)
    expect(store.error).toBe('Title is required')
    expect(getMock).not.toHaveBeenCalled()
    expect(store.loading).toBe(false)
  })
})
