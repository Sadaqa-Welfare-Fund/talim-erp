import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
const putMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, put: putMock }))

import { useCampaignStore } from '~~/layers/campaigns/stores/useCampaignStore'

const CID = 'bdb07276-f453-4d42-8924-303aed790b48'
const MANAGER = { id: 'c0f82899-2915-4877-b2fa-4fa41f8162e8', name: 'Felipe A' }

// Default fixture has NO manager — every campaign predating the picker looks like
// this, and it is the state the required-field rule has to force a fix for.
// `detail({ manager: MANAGER })` covers the assigned side.
function detail(overrides: Record<string, unknown> = {}) {
  return {
    id: CID,
    name: 'Community Resilience Fund',
    description: null,
    campaignType: { id: 't1', name: 'Ramadan', code: null },
    startDate: '2024-01-15T00:00:00+00:00',
    endDate: '2024-12-31T00:00:00+00:00',
    status: { id: 'Draft', name: 'Draft', code: null },
    manager: null,
    createdOnUtc: '2026-07-22T03:38:59Z',
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    ...overrides,
  }
}

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  putMock.mockReset()
})

describe('useCampaignStore.fetchOne', () => {
  it('loads the campaign into current', async () => {
    getMock.mockResolvedValue(detail())
    const store = useCampaignStore()

    await store.fetchOne(CID)

    expect(getMock).toHaveBeenCalledWith(`/api/campaigns/${CID}`)
    expect(store.current?.id).toBe(CID)
    expect(store.current?.manager).toBeNull()
  })

  it('keeps the embedded manager ref, name included', async () => {
    getMock.mockResolvedValue(detail({ manager: MANAGER }))
    const store = useCampaignStore()

    await store.fetchOne(CID)

    // The name comes from the record, which is what lets the form seed the
    // picker and the detail header render without a directory lookup.
    expect(store.current?.manager).toEqual(MANAGER)
  })

  it('degrades to null on failure without throwing', async () => {
    getMock.mockRejectedValue(new Error('boom'))
    const store = useCampaignStore()

    await store.fetchOne(CID)

    expect(store.current).toBeNull()
    expect(store.error).toBeTruthy()
  })
})

describe('useCampaignStore.changeStatus', () => {
  it('PUTs the target status to /status and adopts the response', async () => {
    putMock.mockResolvedValue(detail({ status: { id: 'Active', name: 'Active', code: null } }))
    const store = useCampaignStore()

    const res = await store.changeStatus(CID, 'Active')

    expect(putMock).toHaveBeenCalledWith(`/api/campaigns/${CID}/status`, { status: 'Active' })
    expect(res.isSuccess).toBe(true)
    expect(store.current?.status.id).toBe('Active')
  })

  it('refetches to resync on a rejected transition', async () => {
    putMock.mockRejectedValue(new Error('Cannot transition'))
    getMock.mockResolvedValue(detail({ status: { id: 'Draft', name: 'Draft', code: null } }))
    const store = useCampaignStore()

    const res = await store.changeStatus(CID, 'Completed')

    expect(res.isSuccess).toBe(false)
    expect(getMock).toHaveBeenCalledWith(`/api/campaigns/${CID}`) // resync
    expect(store.error).toBeTruthy()
  })
})

describe('useCampaignStore.update', () => {
  // The write payload stays FLAT (`managerUserId`) while the response embeds
  // `manager` — the contract's asymmetry, exercised in one round trip.
  const payload = {
    name: 'Winter Appeal 2027',
    campaignTypeId: 't2',
    startDate: '2026-03-01T00:00:00.000Z',
    endDate: '2026-07-15T00:00:00.000Z',
    description: null,
    managerUserId: MANAGER.id,
    tagIds: [],
  }

  it('PUTs the full-replace payload and adopts the response', async () => {
    putMock.mockResolvedValue(detail({ name: 'Winter Appeal 2027', manager: MANAGER }))
    const store = useCampaignStore()

    const res = await store.update(CID, payload)

    expect(putMock).toHaveBeenCalledWith(`/api/campaigns/${CID}`, payload)
    expect(res.isSuccess).toBe(true)
    expect(store.current?.name).toBe('Winter Appeal 2027')
    expect(store.current?.manager?.id).toBe(payload.managerUserId)
  })

  it('keeps current on failure', async () => {
    getMock.mockResolvedValue(detail({ name: 'Original' }))
    const store = useCampaignStore()
    await store.fetchOne(CID)

    putMock.mockRejectedValue(new Error('boom'))
    const res = await store.update(CID, payload)

    expect(res.isSuccess).toBe(false)
    expect(store.current?.name).toBe('Original')
  })
})

describe('useCampaignStore.setTags', () => {
  const TAG = { id: 'a1d6c0f2-6f2e-4a4b-9d43-6a9b9a0e7c11', name: 'Donor' }

  it('PUTs only the tag ids to the tags endpoint and adopts the returned campaign', async () => {
    const returned = { ...detail(), tags: [TAG] }
    putMock.mockResolvedValue(returned)
    const store = useCampaignStore()

    const res = await store.setTags(CID, [TAG.id])

    expect(putMock).toHaveBeenCalledWith(`/api/campaigns/${CID}/tags`, { tagIds: [TAG.id] })
    expect(res.isSuccess).toBe(true)
    expect(store.current?.tags).toEqual([TAG])
  })

  it('leaves the read flag alone, so the page does not drop to its spinner', async () => {
    let seen: boolean | undefined
    const store = useCampaignStore()
    putMock.mockImplementation(async () => {
      seen = store.loading
      return { ...detail(), tags: [] }
    })

    await store.setTags(CID, [])

    expect(seen).toBe(false)
  })

  it('reports the failure without touching the campaign', async () => {
    putMock.mockRejectedValue(new Error('A retired tag cannot be newly assigned.'))
    const store = useCampaignStore()

    const res = await store.setTags(CID, [TAG.id])

    expect(res.isSuccess).toBe(false)
    expect(res.isSuccess ? undefined : res.error).toBe('A retired tag cannot be newly assigned.')
    expect(store.current).toBeNull()
  })
})
