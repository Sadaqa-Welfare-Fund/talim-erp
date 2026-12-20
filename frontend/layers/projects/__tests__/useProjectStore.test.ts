import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
const putMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, put: putMock, post: postMock }))

import { useProjectStore } from '~~/layers/projects/stores/useProjectStore'

const PID = 'bdb07276-f453-4d42-8924-303aed790b48'
const MANAGER = { id: 'deac1a44-44b6-4c68-85df-3de4576c7387', name: 'Anil Nepal' }

function detail(overrides: Record<string, unknown> = {}) {
  return {
    id: PID,
    code: 'PRJ-0001',
    title: 'Clean Water Wells',
    status: { id: 'Proposal', name: 'Proposal', code: null },
    // Unassigned by default — every project predating the picker looks like this.
    // `detail({ manager: MANAGER })` covers the assigned side.
    manager: null,
    isPaused: false,
    isDelayed: false,
    isOngoing: false,
    ...overrides,
  }
}

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  putMock.mockReset()
  postMock.mockReset()
})

describe('useProjectStore.fetchOne', () => {
  it('keeps the embedded manager ref, name included', async () => {
    getMock.mockResolvedValue(detail({ manager: MANAGER }))
    const store = useProjectStore()

    await store.fetchOne(PID)

    // Inherited from the LIST model — the detail no longer carries a bare
    // `managerUserId`, so the header and the form seed read the name directly.
    expect(store.current?.manager).toEqual(MANAGER)
  })

  it('treats an unassigned manager as null, not missing', async () => {
    getMock.mockResolvedValue(detail())
    const store = useProjectStore()

    await store.fetchOne(PID)

    expect(store.current?.manager).toBeNull()
  })

  it('keeps the pause actor under its real name, `pausedBy`', async () => {
    getMock.mockResolvedValue(detail({
      isPaused: true,
      pauseReason: 'Awaiting partner sign-off',
      pausedBy: MANAGER,
      pausedOnUtc: '2026-07-28T00:57:35.990907+00:00',
    }))
    const store = useProjectStore()

    await store.fetchOne(PID)

    // `pausedByUserId` never existed on any response — the banner attributes the
    // pause from this embedded ref's name.
    expect(store.current?.pausedBy).toEqual(MANAGER)
  })
})

describe('useProjectStore.changeStatus', () => {
  it('PUTs the target status to /status and adopts the response', async () => {
    putMock.mockResolvedValue(detail({ status: { id: 'Planned', name: 'Planned', code: null } }))
    const store = useProjectStore()

    const res = await store.changeStatus(PID, 'Planned')

    expect(putMock).toHaveBeenCalledWith(`/api/projects/${PID}/status`, { status: 'Planned' })
    expect(res.isSuccess).toBe(true)
    expect(store.current?.status?.id).toBe('Planned')
  })

  it('sends the reason when present, never an actor', async () => {
    putMock.mockResolvedValue(detail({ status: { id: 'Rejected', name: 'Rejected', code: null } }))
    const store = useProjectStore()

    await store.changeStatus(PID, 'Rejected', 'Out of budget')

    expect(putMock).toHaveBeenCalledWith(`/api/projects/${PID}/status`, {
      status: 'Rejected',
      reason: 'Out of budget',
    })
  })

  it('omits an empty reason from the body', async () => {
    putMock.mockResolvedValue(detail())
    const store = useProjectStore()

    await store.changeStatus(PID, 'Cancelled', undefined)

    expect(putMock).toHaveBeenCalledWith(`/api/projects/${PID}/status`, { status: 'Cancelled' })
  })

  it('refetches to resync on a rejected transition', async () => {
    putMock.mockRejectedValue(new Error('Cannot transition'))
    getMock.mockResolvedValue(detail({ status: { id: 'Proposal', name: 'Proposal', code: null } }))
    const store = useProjectStore()

    const res = await store.changeStatus(PID, 'Completed')

    expect(res.isSuccess).toBe(false)
    expect(getMock).toHaveBeenCalledWith(`/api/projects/${PID}`) // resync
    expect(store.error).toBeTruthy()
  })
})

describe('useProjectStore.setPause', () => {
  it('POSTs isPaused true with an optional reason', async () => {
    postMock.mockResolvedValue(detail({ isPaused: true }))
    const store = useProjectStore()

    const res = await store.setPause(PID, true, 'Awaiting confirmation')

    expect(postMock).toHaveBeenCalledWith(`/api/projects/${PID}/pause`, {
      isPaused: true,
      reason: 'Awaiting confirmation',
    })
    expect(res.isSuccess).toBe(true)
    expect(store.current?.isPaused).toBe(true)
  })

  it('POSTs isPaused false without a reason on resume', async () => {
    postMock.mockResolvedValue(detail({ isPaused: false }))
    const store = useProjectStore()

    await store.setPause(PID, false)

    expect(postMock).toHaveBeenCalledWith(`/api/projects/${PID}/pause`, { isPaused: false })
  })

  it('refetches to resync on a rejected pause', async () => {
    postMock.mockRejectedValue(new Error('Cannot pause'))
    getMock.mockResolvedValue(detail())
    const store = useProjectStore()

    const res = await store.setPause(PID, true)

    expect(res.isSuccess).toBe(false)
    expect(getMock).toHaveBeenCalledWith(`/api/projects/${PID}`)
    expect(store.error).toBeTruthy()
  })
})

describe('useProjectStore.setTags', () => {
  const TAG = { id: 'a1d6c0f2-6f2e-4a4b-9d43-6a9b9a0e7c11', name: 'Donor' }

  it('PUTs only the tag ids to the tags endpoint and adopts the returned project', async () => {
    const returned = { ...detail(), tags: [TAG] }
    putMock.mockResolvedValue(returned)
    const store = useProjectStore()

    const res = await store.setTags(PID, [TAG.id])

    expect(putMock).toHaveBeenCalledWith(`/api/projects/${PID}/tags`, { tagIds: [TAG.id] })
    expect(res.isSuccess).toBe(true)
    expect(store.current?.tags).toEqual([TAG])
  })

  it('leaves the read flag alone, so the page does not drop to its spinner', async () => {
    let seen: boolean | undefined
    const store = useProjectStore()
    putMock.mockImplementation(async () => {
      seen = store.loading
      return { ...detail(), tags: [] }
    })

    await store.setTags(PID, [])

    expect(seen).toBe(false)
  })

  it('reports the failure without touching the project', async () => {
    putMock.mockRejectedValue(new Error('A retired tag cannot be newly assigned.'))
    const store = useProjectStore()

    const res = await store.setTags(PID, [TAG.id])

    expect(res.isSuccess).toBe(false)
    expect(res.isSuccess ? undefined : res.error).toBe('A retired tag cannot be newly assigned.')
    expect(store.current).toBeNull()
  })
})
