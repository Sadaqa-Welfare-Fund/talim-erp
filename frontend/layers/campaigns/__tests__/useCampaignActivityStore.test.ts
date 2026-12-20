import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { useCampaignActivityStore } from '~~/layers/campaigns/stores/useCampaignActivityStore'

const ROUTE = '/api/campaigns/c1/activity'

function entry(id: string) {
  return { id, action: 'Activated', description: 'Campaign activated.', occurredOnUtc: '2026-07-22T00:00:00Z', createdBy: null }
}
function page(items: string[], pageNumber: number, totalCount: number) {
  return { items: items.map(entry), page: pageNumber, pageSize: 5, totalCount, totalPages: Math.ceil(totalCount / 5) }
}
function lastParams() {
  return getMock.mock.calls.at(-1)![1] as Record<string, unknown>
}

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  getMock.mockImplementation((_r: string, p: { pageNumber: number }) => Promise.resolve(page(['a'], p.pageNumber, 1)))
})

describe('useCampaignActivityStore', () => {
  it('loadFor requests page 1 at size five', async () => {
    const store = useCampaignActivityStore()
    await store.loadFor('c1')
    expect(getMock).toHaveBeenCalledWith(ROUTE, { pageNumber: 1, pageSize: 5 })
    expect(store.items.map((i) => i.id)).toEqual(['a'])
  })

  it('setPage translates zero-based to one-based', async () => {
    const store = useCampaignActivityStore()
    await store.loadFor('c1')
    await store.setPage({ page: 2 })
    expect(lastParams()).toMatchObject({ pageNumber: 3, pageSize: 5 })
  })

  it('makes no request before a campaign is loaded', async () => {
    const store = useCampaignActivityStore()
    await store.setPage({ page: 1 })
    expect(getMock).not.toHaveBeenCalled()
  })
})
