import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
const putMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, put: putMock }))

import { useTaskStore } from '~~/layers/tasks/stores/useTaskStore'

const ID = 't1'

function task(overrides: Record<string, unknown> = {}) {
  return {
    id: ID,
    title: 'Review partner application',
    status: { id: 'Pending', name: 'Pending', code: null },
    isBlocked: false,
    blockReason: null,
    blockedBy: null,
    blockedOnUtc: null,
    tags: [],
    ...overrides,
  }
}
function lastPutBody(): Record<string, unknown> {
  return putMock.mock.calls.at(-1)![1] as Record<string, unknown>
}

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  putMock.mockReset()
  getMock.mockResolvedValue(task())
  putMock.mockResolvedValue(task())
})

describe('useTaskStore.fetchOne', () => {
  it('adopts the returned task', async () => {
    const store = useTaskStore()
    await store.fetchOne(ID)
    expect(getMock).toHaveBeenCalledWith(`/api/tasks/${ID}`)
    expect(store.current?.id).toBe(ID)
    expect(store.loading).toBe(false)
  })

  it('leaves no task held when the request fails', async () => {
    const store = useTaskStore()
    await store.fetchOne(ID)
    expect(store.current).not.toBeNull()

    getMock.mockRejectedValue(new Error('Boom'))
    await store.fetchOne(ID)

    // The page keys its unavailable state off a null entity, so a failed fetch
    // must not leave the previous task on screen.
    expect(store.current).toBeNull()
    expect(store.error).toBe('Boom')
    expect(store.loading).toBe(false)
  })
})

describe('useTaskStore.changeStatus', () => {
  it('sends the target status and omits an empty reason', async () => {
    const store = useTaskStore()
    await store.changeStatus(ID, 'InProgress')
    expect(putMock).toHaveBeenCalledWith(`/api/tasks/${ID}/status`, { status: 'InProgress' })
    expect(lastPutBody()).not.toHaveProperty('reason')
  })

  it('sends a non-empty reason', async () => {
    const store = useTaskStore()
    await store.changeStatus(ID, 'Cancelled', 'No longer needed')
    expect(lastPutBody()).toMatchObject({ status: 'Cancelled', reason: 'No longer needed' })
  })

  it('adopts the returned task wholesale', async () => {
    putMock.mockResolvedValue(task({ status: { id: 'InProgress', name: 'In Progress', code: null } }))
    const store = useTaskStore()

    const res = await store.changeStatus(ID, 'InProgress')

    expect(res.isSuccess).toBe(true)
    expect(store.current?.status?.id).toBe('InProgress')
  })

  it('refetches and reports the failure when the server rejects', async () => {
    const store = useTaskStore()
    putMock.mockRejectedValue(new Error('Cannot complete a task in Pending status.'))

    const res = await store.changeStatus(ID, 'Completed')

    // The control keys off the current status, so a rejection means that status
    // was stale — resync or the menu keeps offering the refused move.
    expect(res.isSuccess).toBe(false)
    expect(getMock).toHaveBeenCalledWith(`/api/tasks/${ID}`)
    expect(store.error).toBe('Cannot complete a task in Pending status.')
    expect(store.loading).toBe(false)
  })

  it('keeps the task on screen when the resync fails too', async () => {
    const store = useTaskStore()
    await store.fetchOne(ID)

    // A rejection is the EXPECTED path — it is why the resync runs at all. If a
    // blip on the follow-up GET could null the entity, the page would render
    // "Task not found" for a task that plainly exists.
    putMock.mockRejectedValue(new Error('Cannot complete a task in Pending status.'))
    getMock.mockRejectedValue(new Error('Network blip'))

    const res = await store.changeStatus(ID, 'Completed')

    expect(res.isSuccess).toBe(false)
    expect(store.current?.id).toBe(ID)
    // The caller's failure is reported, not the resync's — that is the one the
    // user acted on.
    expect(store.error).toBe('Cannot complete a task in Pending status.')
  })

  it('never blanks the held task while resyncing', async () => {
    const store = useTaskStore()
    await store.fetchOne(ID)

    // Blanking mid-resync would unmount the detail subtree: a spinner flash and
    // the tab strip snapping back to Overview on every rejected move.
    const seen: (string | null)[] = []
    putMock.mockRejectedValue(new Error('Rejected'))
    getMock.mockImplementation(() => {
      seen.push(store.current?.id ?? null)
      return Promise.resolve(task())
    })

    await store.changeStatus(ID, 'Completed')

    expect(seen).toEqual([ID])
  })
})

describe('useTaskStore.setBlock', () => {
  it('blocks with an optional reason', async () => {
    const store = useTaskStore()
    await store.setBlock(ID, true, 'Waiting on partner documents')
    expect(putMock).toHaveBeenCalledWith(`/api/tasks/${ID}/block`, {
      isBlocked: true,
      reason: 'Waiting on partner documents',
    })
  })

  it('blocks without a reason', async () => {
    const store = useTaskStore()
    await store.setBlock(ID, true)
    expect(lastPutBody()).toEqual({ isBlocked: true })
  })

  it('unblocks, sending no reason', async () => {
    const store = useTaskStore()
    await store.setBlock(ID, false)
    expect(lastPutBody()).toEqual({ isBlocked: false })
  })

  it('takes the server as truth when a cancellation clears the block', async () => {
    // The whole reason mutations adopt the response wholesale: cancelling clears
    // the block SERVER-side. Patching fields locally would leave the blocked
    // banner alive on a cancelled task.
    const store = useTaskStore()
    getMock.mockResolvedValue(task({ isBlocked: true, blockReason: 'Waiting' }))
    await store.fetchOne(ID)
    expect(store.current?.isBlocked).toBe(true)

    putMock.mockResolvedValue(task({
      status: { id: 'Cancelled', name: 'Cancelled', code: null },
      isBlocked: false,
      blockReason: null,
    }))
    await store.changeStatus(ID, 'Cancelled')

    expect(store.current?.isBlocked).toBe(false)
    expect(store.current?.status?.id).toBe('Cancelled')
  })

  it('resyncs when the server rejects a block', async () => {
    const store = useTaskStore()
    putMock.mockRejectedValue(new Error('Cannot block a task in Completed status.'))

    const res = await store.setBlock(ID, true)

    expect(res.isSuccess).toBe(false)
    expect(getMock).toHaveBeenCalledWith(`/api/tasks/${ID}`)
    expect(store.error).toBe('Cannot block a task in Completed status.')
  })
})
