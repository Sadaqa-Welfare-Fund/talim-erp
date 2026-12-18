// @vitest-environment nuxt
/**
 * The interaction history page. On a desktop: a bar with the module chips, the
 * person and the Filters popover (action, window), the day-grouped feed and the
 * pager. On a phone, the shape the other lists take: the bar keeps the chips and
 * one Filters button (`InteractionFiltersSheet`), and the pager gives way to
 * Load more.
 */
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia, type Pinia } from 'pinia'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {}, handleAuthFailure: async () => {} }))

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))
mockNuxtImport('navigateTo', () => vi.fn())
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true, id: { value: 'u1' } }))
const screen = vi.hoisted(() => ({ phone: false }))
mockNuxtImport('useMediaQuery', () => (q: string) => ref(q.includes('767') ? screen.phone : false))

import InteractionsPage from '~~/layers/interactions/pages/interactions/index.vue'
import { useInteractionFeedStore } from '~~/layers/interactions/stores/useInteractionFeedStore'

const entry = (id: string) => ({
  id,
  entityType: 'Partners',
  entityId: 'p1',
  entityName: `Partner ${id}`,
  action: 'Approved',
  description: 'Approved after review.',
  occurredOnUtc: '2026-11-30T09:00:00Z',
  actor: { id: 'u2', name: 'Amina Yusuf' },
})

const entries = (n: number, from = 0) => Array.from({ length: n }, (_, i) => entry(`e${from + i}`))

function serve(pages: Record<number, unknown[]>, totalCount: number, pageSize = 20) {
  getMock.mockImplementation((u: string, params: Record<string, unknown> = {}) => {
    if (u === '/api/interactions/actions') return Promise.resolve([])
    const n = Number(params.pageNumber ?? 1)
    return Promise.resolve({ items: pages[n] ?? [], page: n, pageSize, totalCount, totalPages: Math.ceil(totalCount / pageSize) })
  })
}

beforeEach(() => {
  screen.phone = false
  getMock.mockReset()
  serve({ 1: entries(20), 2: entries(20, 20), 3: entries(5, 40) }, 45)
})

afterEach(() => {
  Object.assign(useInteractionFeedStore(useNuxtApp().$pinia as Pinia), {
    entityTypes: [], actorUserId: null, from: null, to: null, action: null, pageNumber: 1, pageSize: 20,
  })
})

async function mountPage() {
  setActivePinia(createPinia())
  const wrapper = await mountSuspended(InteractionsPage)
  await flushPromises()
  return wrapper
}

const bar = (w: Awaited<ReturnType<typeof mountPage>>) => w.find('[data-testid="interactions-filter-bar"]')

describe('interaction history on a desktop', () => {
  it('holds the module chips, the person and the Filters popover in the bar', async () => {
    const wrapper = await mountPage()

    expect(bar(wrapper).find('[role="group"][aria-label="Module"]').exists()).toBe(true)
    expect(bar(wrapper).findComponent({ name: 'UserPicker' }).exists()).toBe(true)
    expect(bar(wrapper).text()).toContain('Filters')
    expect(bar(wrapper).find('[data-test="interaction-filters-phone-trigger"]').exists()).toBe(false)
  })

  it('pages the feed rather than loading more', async () => {
    const wrapper = await mountPage()

    expect(wrapper.find('[data-testid="interactions-load-more"]').exists()).toBe(false)
  })
})

describe('interaction history on a phone', () => {
  beforeEach(() => { screen.phone = true })

  it('holds the module chips and one Filters button in the bar', async () => {
    const wrapper = await mountPage()

    expect(bar(wrapper).find('[role="group"][aria-label="Module"]').exists()).toBe(true)
    expect(bar(wrapper).find('[data-test="interaction-filters-phone-trigger"]').exists()).toBe(true)
    expect(bar(wrapper).findComponent({ name: 'UserPicker' }).exists()).toBe(false)
  })

  it('appends the next page on Load more and says how many are shown', async () => {
    const wrapper = await mountPage()
    expect(wrapper.find('[data-testid="interactions-phone-count"]').text()).toBe('Showing 20 of 45 actions')

    await wrapper.find('[data-testid="interactions-load-more"]').trigger('click')
    await flushPromises()

    expect(wrapper.find('[data-testid="interactions-phone-count"]').text()).toBe('Showing 40 of 45 actions')
    expect(wrapper.text()).toContain('Partner e39')
  })

  it('hides Load more once every action is shown', async () => {
    serve({ 1: entries(5) }, 5)
    const wrapper = await mountPage()

    expect(wrapper.find('[data-testid="interactions-load-more"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="interactions-phone-count"]').text()).toBe('Showing 5 of 5 actions')
  })
})
