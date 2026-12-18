// @vitest-environment nuxt
/**
 * The campaigns list's filters as a DRAFT, applied at once — shared by the
 * desktop popover and the phone sheet. Nothing reaches the store or the network
 * until apply; Status belongs to whoever shows it (the bar on a desktop, the
 * sheet on a phone).
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

// See UserMenu.test.ts: the identity layer's route middleware hangs on the real useAuth().
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const getMock = vi.hoisted(() => vi.fn(() => Promise.resolve({
  items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0,
})))
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import {
  STATUS_OPTIONS,
  useCampaignFilterDraft,
} from '~~/layers/campaigns/composables/useCampaignFilterDraft'
import { useCampaignsListStore } from '~~/layers/campaigns/stores/useCampaignsListStore'

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockClear()
})

const listCalls = () =>
  (getMock.mock.calls as unknown as [string, Record<string, unknown>][]).filter(([u]) => u === '/api/campaigns')

describe('campaign status options', () => {
  it('offers All and the four working statuses; Archived stays behind its switch', () => {
    expect(STATUS_OPTIONS.map((o) => o.label)).toEqual(['All', 'Draft', 'Planned', 'Active', 'Completed'])
  })
})

describe('useCampaignFilterDraft', () => {
  it('seeds from the store, without sharing its arrays', () => {
    const store = useCampaignsListStore()
    store.campaignTypeIds = ['t1']
    store.tagIds = ['g1']
    store.from = '2026-01-01'
    store.includeArchived = true
    const { draft, seed } = useCampaignFilterDraft({ withStatus: false })

    seed()
    draft.campaignTypeIds.push('t2')

    expect(draft).toMatchObject({ tagIds: ['g1'], from: '2026-01-01', to: null, includeArchived: true })
    expect(store.campaignTypeIds).toEqual(['t1'])
  })

  it('applies the draft with one fetch from page 1', async () => {
    const store = useCampaignsListStore()
    store.pageNumber = 3
    const { draft, seed, apply } = useCampaignFilterDraft({ withStatus: false })
    seed()
    draft.campaignTypeIds = ['t1']
    draft.to = '2026-12-31'
    draft.includeArchived = true

    expect(listCalls()).toHaveLength(0)
    await apply()

    expect(listCalls()).toHaveLength(1)
    expect(listCalls()[0]![1]).toMatchObject({
      pageNumber: 1, campaignTypeIds: ['t1'], to: '2026-12-31', includeArchived: true,
    })
  })

  it('leaves the status alone when the bar owns it', async () => {
    const store = useCampaignsListStore()
    const { draft, seed, apply } = useCampaignFilterDraft({ withStatus: false })
    seed()
    store.status = 'Active' // picked in the bar while the popover was open
    draft.tagIds = ['g1']

    await apply()

    expect(store.status).toBe('Active')
  })

  it('writes the status back when the sheet owns it', async () => {
    const store = useCampaignsListStore()
    const { seed, apply, statusChoice } = useCampaignFilterDraft({ withStatus: true })
    seed()
    statusChoice.value = 'Planned'
    await apply()
    expect(store.status).toBe('Planned')

    seed()
    statusChoice.value = 'all'
    await apply()
    expect(store.status).toBeNull()
  })

  it('clears the draft without touching the store', () => {
    const store = useCampaignsListStore()
    store.tagIds = ['g1']
    store.includeArchived = true
    const { draft, seed, clear } = useCampaignFilterDraft({ withStatus: true })
    seed()

    clear()

    expect(draft).toMatchObject({ status: null, campaignTypeIds: [], tagIds: [], from: null, to: null, includeArchived: false })
    expect(store.tagIds).toEqual(['g1'])
  })

  it('counts the groups the list is filtered by, the date window as one', () => {
    const store = useCampaignsListStore()
    const popover = useCampaignFilterDraft({ withStatus: false })
    const sheet = useCampaignFilterDraft({ withStatus: true })
    expect(popover.activeCount.value).toBe(0)

    store.status = 'Draft'
    store.campaignTypeIds = ['t1']
    store.from = '2026-01-01'
    store.to = '2026-02-01'
    store.includeArchived = true

    expect(popover.activeCount.value).toBe(3)
    expect(sheet.activeCount.value).toBe(4)
  })

  it('bridges the date pickers to local ISO days, never through UTC', () => {
    const { draft, fromDate, toDate } = useCampaignFilterDraft({ withStatus: false })
    draft.from = '2026-03-01'

    expect(fromDate.value).toEqual(new Date(2026, 2, 1))
    expect(toDate.value).toBeNull()

    toDate.value = new Date(2026, 11, 31, 23, 30)
    expect(draft.to).toBe('2026-12-31')
    fromDate.value = null
    expect(draft.from).toBeNull()
  })
})
