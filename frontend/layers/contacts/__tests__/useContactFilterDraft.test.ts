// @vitest-environment nuxt
/**
 * The contacts list's filters as a DRAFT, applied at once — shared by the
 * desktop popover and the phone sheet. Nothing reaches the store or the network
 * until apply; Status belongs to whoever shows it.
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

import { useContactFilterDraft } from '~~/layers/contacts/composables/useContactFilterDraft'
import { useContactsListStore } from '~~/layers/contacts/stores/useContactsListStore'

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockClear()
})

const listCalls = () =>
  (getMock.mock.calls as unknown as [string, Record<string, unknown>][]).filter(([u]) => u === '/api/contacts')

describe('useContactFilterDraft', () => {
  it('seeds from the store, without sharing its arrays', () => {
    const store = useContactsListStore()
    store.countryIds = ['jo']
    store.tagIds = ['t1']
    const { draft, seed } = useContactFilterDraft({ withStatus: false })

    seed()
    draft.countryIds.push('lb')

    expect(draft.tagIds).toEqual(['t1'])
    expect(store.countryIds).toEqual(['jo'])
  })

  it('leaves the store and the network alone until apply', () => {
    const store = useContactsListStore()
    const { draft, seed } = useContactFilterDraft({ withStatus: true })
    seed()

    draft.languageIds = ['ar']
    draft.isActive = false

    expect(store.languageIds).toEqual([])
    expect(store.isActive).toBe(true)
    expect(getMock).not.toHaveBeenCalled()
  })

  it('apply writes every field, then fetches ONCE from page 1', async () => {
    const store = useContactsListStore()
    store.pageNumber = 3
    const { draft, seed, apply } = useContactFilterDraft({ withStatus: true })
    seed()

    draft.isActive = false
    draft.countryIds = ['jo']
    draft.languageIds = ['ar']
    draft.tagIds = ['t1']
    await apply()

    expect(store.isActive).toBe(false)
    expect(store.countryIds).toEqual(['jo'])
    expect(store.languageIds).toEqual(['ar'])
    expect(store.tagIds).toEqual(['t1'])
    expect(listCalls()).toHaveLength(1)
    expect(listCalls()[0]![1]).toEqual(expect.objectContaining({ pageNumber: 1, isActive: false }))
  })

  it('without status, never writes a stale status back', async () => {
    const store = useContactsListStore()
    const { seed, apply } = useContactFilterDraft({ withStatus: false })
    seed()
    store.isActive = true // picked in the bar while the popover was open

    await apply()

    expect(store.isActive).toBe(true)
  })

  it('clear returns the draft to defaults only (status back to Active)', () => {
    const store = useContactsListStore()
    store.countryIds = ['jo']
    store.isActive = undefined
    const { draft, seed, clear } = useContactFilterDraft({ withStatus: true })
    seed()

    clear()

    expect(draft.countryIds).toEqual([])
    expect(draft.isActive).toBe(true)
    expect(store.countryIds).toEqual(['jo'])
    expect(store.isActive).toBeUndefined()
  })

  it('counts active groups in the store, status only when it holds it', () => {
    const store = useContactsListStore()
    store.countryIds = ['jo', 'lb']
    store.tagIds = ['t1']
    store.isActive = false
    store.search = 'rania'

    expect(useContactFilterDraft({ withStatus: false }).activeCount.value).toBe(2)
    expect(useContactFilterDraft({ withStatus: true }).activeCount.value).toBe(3)
  })
})
