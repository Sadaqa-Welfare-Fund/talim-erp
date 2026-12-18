// @vitest-environment nuxt
/**
 * The campaigns list's Filters popover on a desktop: Type, the run window,
 * Tags and Include archived — everything the bar does not hold. Status stays
 * in the bar, so the popover neither counts nor writes it.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'
import { flushPromises } from '@vue/test-utils'
import { defineComponent, h } from 'vue'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))
mockNuxtImport('useCataloguesStore', () => () => ({
  ensureLoaded: vi.fn(),
  options: () => [],
  optionsForFilter: () => [],
}))

import CampaignFilters from '~~/layers/campaigns/components/CampaignFilters.vue'
import { useCampaignsListStore } from '~~/layers/campaigns/stores/useCampaignsListStore'

/** The popover, its content drawn in place while open. */
const PopoverStub = defineComponent({
  name: 'UPopover',
  props: { open: Boolean },
  emits: ['update:open'],
  setup: (p, { slots, emit }) => () => h('div', [
    h('div', { 'data-test': 'anchor', onClick: () => emit('update:open', true) }, slots.default?.()),
    p.open ? h('section', { 'data-test': 'popover' }, slots.content?.()) : null,
  ]),
})

async function mountFilters(filters: Partial<ReturnType<typeof useCampaignsListStore>> = {}) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const store = useCampaignsListStore()
  Object.assign(store, filters)
  const wrapper = await mountSuspended(CampaignFilters, {
    global: { plugins: [pinia], stubs: { UPopover: PopoverStub } },
  })
  return { wrapper, store }
}

beforeEach(() => {
  getMock.mockReset()
  getMock.mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })
})

describe('CampaignFilters', () => {
  it('counts the groups set, status left to the bar', async () => {
    const { wrapper } = await mountFilters({ status: 'Active', tagIds: ['g1'], to: '2026-12-31' })
    expect(wrapper.find('[data-test="campaign-filters-count"]').text()).toBe('2')
  })

  it('holds Type, Running between, Tags and Include archived', async () => {
    const { wrapper } = await mountFilters()
    await wrapper.find('[data-test="anchor"]').trigger('click')
    const text = wrapper.find('[data-test="popover"]').text()
    for (const label of ['Type', 'Running between', 'Tags', 'Include archived']) expect(text).toContain(label)
  })

  it('applies with one fetch and keeps the bar status', async () => {
    const { wrapper, store } = await mountFilters({ status: 'Draft' })
    await wrapper.find('[data-test="anchor"]').trigger('click')
    await flushPromises()
    getMock.mockClear()

    await wrapper.find('[data-test="campaign-filters-apply"]').trigger('click')
    await flushPromises()

    expect(getMock).toHaveBeenCalledTimes(1)
    expect(getMock).toHaveBeenCalledWith('/api/campaigns', expect.objectContaining({ status: 'Draft', pageNumber: 1 }))
    expect(wrapper.find('[data-test="popover"]').exists()).toBe(false)
    expect(store.status).toBe('Draft')
  })
})
