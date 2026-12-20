import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { usePartnerFilterDraft } from '~~/layers/partners/composables/usePartnerFilterDraft'
import { usePartnersStore } from '~~/layers/partners/stores/usePartnersStore'

const listCalls = () => (getMock.mock.calls as unknown as [string, Record<string, unknown>][])
  .filter(([path]) => path === '/api/partners')

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  getMock.mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })
})

describe('usePartnerFilterDraft without status (desktop popover)', () => {
  it('leaves status out of the count', () => {
    const store = usePartnersStore()
    store.status = 'Active'
    const d = usePartnerFilterDraft({ withStatus: false })
    expect(d.activeCount.value).toBe(0)
  })

  it('never writes status, which the bar owns', async () => {
    const store = usePartnersStore()
    const d = usePartnerFilterDraft({ withStatus: false })
    d.seed()
    store.status = 'Draft' // changed by the bar after the draft was taken
    await d.apply()
    expect(store.status).toBe('Draft')
  })
})

describe('usePartnerFilterDraft with status (phone sheet)', () => {
  it('counts status, since the phone bar does not show it', () => {
    const store = usePartnersStore()
    store.status = 'Active'
    store.riskLevel = 'High'
    const d = usePartnerFilterDraft({ withStatus: true })
    expect(d.activeCount.value).toBe(2)
  })

  it('seeds status and writes it back on apply, with one fetch from page 1', async () => {
    const store = usePartnersStore()
    store.status = 'Active'
    store.pageNumber = 3
    const d = usePartnerFilterDraft({ withStatus: true })
    d.seed()
    expect(d.draft.status).toBe('Active')

    d.draft.status = 'Suspended'
    expect(store.status).toBe('Active')
    await d.apply()

    expect(store.status).toBe('Suspended')
    expect(listCalls()).toHaveLength(1)
    expect(listCalls()[0]![1]).toMatchObject({ pageNumber: 1, status: 'Suspended' })
  })

  it('clear empties status too, and keeps the search', async () => {
    const store = usePartnersStore()
    store.status = 'Active'
    store.search = 'acme'
    const d = usePartnerFilterDraft({ withStatus: true })
    d.seed()
    d.clear()
    await d.apply()
    expect(store.status).toBeNull()
    expect(store.search).toBe('acme')
  })
})
