// @vitest-environment nuxt
/**
 * The projects list's filters as a DRAFT, applied at once — shared by the
 * desktop popover and the phone sheet. Nothing reaches the store or the network
 * until apply.
 *
 * Status is split: the working statuses live in the bar on a desktop, and the
 * two closed ones (Rejected, Cancelled) in the popover, where picking one
 * replaces the bar's choice. On a phone the sheet holds all of them.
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
  CLOSED_STATUS_OPTIONS,
  PRIORITY_OPTIONS,
  STATUS_OPTIONS,
  useProjectFilterDraft,
} from '~~/layers/projects/composables/useProjectFilterDraft'
import { useProjectsListStore } from '~~/layers/projects/stores/useProjectsListStore'

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockClear()
})

const listCalls = () =>
  (getMock.mock.calls as unknown as [string, Record<string, unknown>][]).filter(([u]) => u === '/api/projects')

describe('project filter options', () => {
  it('offers All and the five working statuses in the bar', () => {
    expect(STATUS_OPTIONS.map((o) => o.label)).toEqual(['All', 'Draft', 'Proposal', 'Planned', 'In progress', 'Completed'])
    expect(STATUS_OPTIONS.find((o) => o.label === 'In progress')!.value).toBe('InProgress')
  })

  it('keeps the two closed statuses apart', () => {
    expect(CLOSED_STATUS_OPTIONS.map((o) => o.value)).toEqual(['Rejected', 'Cancelled'])
  })

  it('offers the four priorities by enum name', () => {
    expect(PRIORITY_OPTIONS.map((o) => o.value)).toEqual(['Low', 'Medium', 'High', 'Urgent'])
  })
})

describe('useProjectFilterDraft', () => {
  it('seeds from the store, without sharing its arrays', () => {
    const store = useProjectsListStore()
    store.priority = 'High'
    store.countryIds = ['c1']
    store.projectTypeIds = ['t1']
    store.from = '2026-01-01'
    const { draft, seed } = useProjectFilterDraft({ withStatus: false })

    seed()
    draft.countryIds.push('c2')

    expect(draft).toMatchObject({ priority: 'High', projectTypeIds: ['t1'], from: '2026-01-01', to: null })
    expect(store.countryIds).toEqual(['c1'])
  })

  it('applies the draft with one fetch from page 1', async () => {
    const store = useProjectsListStore()
    store.pageNumber = 3
    const { draft, seed, apply } = useProjectFilterDraft({ withStatus: false })
    seed()
    draft.priority = 'Urgent'
    draft.countryIds = ['c1']
    draft.tagIds = ['g1']

    expect(listCalls()).toHaveLength(0)
    await apply()

    expect(listCalls()).toHaveLength(1)
    expect(listCalls()[0]![1]).toMatchObject({ pageNumber: 1, priority: 'Urgent', countryIds: ['c1'], tagIds: ['g1'] })
  })

  it('clears the draft without touching the store', () => {
    const store = useProjectsListStore()
    store.priority = 'Low'
    const { draft, seed, clear } = useProjectFilterDraft({ withStatus: true })
    seed()

    clear()

    expect(draft).toMatchObject({ status: null, priority: null, countryIds: [], from: null })
    expect(store.priority).toBe('Low')
  })

  describe('on a desktop (status in the bar)', () => {
    it('leaves the bar\'s working status alone', async () => {
      const store = useProjectsListStore()
      store.status = 'Planned'
      const { seed, apply } = useProjectFilterDraft({ withStatus: false })
      seed()
      store.status = 'Draft' // picked in the bar while the popover was open

      await apply()

      expect(store.status).toBe('Draft')
    })

    it('lets a closed status replace the bar\'s choice', async () => {
      const store = useProjectsListStore()
      store.status = 'Planned'
      const { closedStatus, seed, apply } = useProjectFilterDraft({ withStatus: false })
      seed()

      closedStatus.value = 'Rejected'
      await apply()

      expect(store.status).toBe('Rejected')
    })

    it('hands the bar back its own choice when the closed status is unpicked', async () => {
      const store = useProjectsListStore()
      store.status = 'Planned'
      const { closedStatus, seed, apply } = useProjectFilterDraft({ withStatus: false })
      seed()
      closedStatus.value = 'Cancelled'
      closedStatus.value = null

      await apply()

      expect(store.status).toBe('Planned')
    })

    it('clears a closed status the list is filtered by', async () => {
      const store = useProjectsListStore()
      store.status = 'Cancelled'
      const { closedStatus, seed, apply } = useProjectFilterDraft({ withStatus: false })
      seed()
      expect(closedStatus.value).toBe('Cancelled')

      closedStatus.value = null
      await apply()

      expect(store.status).toBeNull()
    })

    it('counts the popover\'s groups, a closed status among them but not a working one', () => {
      const store = useProjectsListStore()
      const { activeCount } = useProjectFilterDraft({ withStatus: false })
      store.status = 'Planned'
      store.priority = 'High'
      store.countryIds = ['c1']
      store.from = '2026-01-01'
      store.to = '2026-02-01'
      expect(activeCount.value).toBe(3)

      store.status = 'Rejected'
      expect(activeCount.value).toBe(4)
    })
  })

  describe('on a phone (status in the sheet)', () => {
    it('writes any status back', async () => {
      const store = useProjectsListStore()
      const { statusChoice, seed, apply } = useProjectFilterDraft({ withStatus: true })
      seed()

      statusChoice.value = 'InProgress'
      await apply()

      expect(store.status).toBe('InProgress')
    })

    it('counts the status among the active groups', () => {
      const store = useProjectsListStore()
      const { activeCount } = useProjectFilterDraft({ withStatus: true })
      store.status = 'Planned'
      store.tagIds = ['g1']
      expect(activeCount.value).toBe(2)
    })
  })
})
