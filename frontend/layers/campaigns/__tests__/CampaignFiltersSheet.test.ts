// @vitest-environment nuxt
/**
 * The campaigns list's filters on a phone: a square button in the bar, counting
 * what is set, opening a bottom sheet with every filter — Status as chips; Type
 * and Tags as rows opening a full-screen picker; the run window as From/To;
 * Include archived as a switch.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'
import { flushPromises } from '@vue/test-utils'
import { defineComponent, h } from 'vue'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

const CATALOGUES: Record<string, { id: string, name: string }[]> = {
  campaignType: [{ id: 't1', name: 'Emergency' }, { id: 't2', name: 'Seasonal appeal' }],
  tag: [{ id: 'g1', name: 'Gaza' }],
}
mockNuxtImport('useCataloguesStore', () => () => ({
  ensureLoaded: vi.fn(),
  options: (key: string) => CATALOGUES[key] ?? [],
  optionsForFilter: (key: string) => CATALOGUES[key] ?? [],
  resolve: (key: string, id: string) => CATALOGUES[key]?.find((o) => o.id === id)?.name ?? id,
}))

import CampaignFiltersSheet from '~~/layers/campaigns/components/CampaignFiltersSheet.vue'
import { useCampaignsListStore } from '~~/layers/campaigns/stores/useCampaignsListStore'

/** The sheet, its slots drawn in place while open. */
const SlideoverStub = defineComponent({
  name: 'USlideover',
  props: { open: Boolean, title: String, side: String },
  emits: ['update:open'],
  setup: (p, { slots }) => () => h('div', [
    slots.default?.(),
    p.open ? h('section', { 'data-test': 'sheet', 'data-side': p.side }, [h('h2', p.title), slots.body?.(), slots.footer?.()]) : null,
  ]),
})

/** The picker, reduced to what the sheet hands it. */
const PickerStub = defineComponent({
  name: 'PartnerFilterPicker',
  props: { open: Boolean, title: String, multiple: Boolean, modelValue: [String, Array, null] },
  emits: ['update:open', 'update:modelValue'],
  setup: (p) => () => p.open ? h('div', { 'data-test': 'picker', 'data-title': p.title }) : null,
})

type Store = ReturnType<typeof useCampaignsListStore>
type Filters = Partial<Pick<Store, 'search' | 'status' | 'campaignTypeIds' | 'tagIds' | 'from' | 'to' | 'includeArchived'>>

async function mountSheet(filters: Filters = {}) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const store = useCampaignsListStore()
  Object.assign(store, filters)
  const wrapper = await mountSuspended(CampaignFiltersSheet, {
    global: { plugins: [pinia], stubs: { USlideover: SlideoverStub, PartnerFilterPicker: PickerStub } },
  })
  return { wrapper, store }
}
type Wrapper = Awaited<ReturnType<typeof mountSheet>>['wrapper']

const trigger = (w: Wrapper) => w.find('[data-test="campaign-filters-phone-trigger"]')

async function open(w: Wrapper) {
  await trigger(w).trigger('click')
  await flushPromises()
  return w.find('[data-test="sheet"]')
}

const statusChip = (w: Wrapper, label: string) =>
  w.find('[data-test="sheet-status"]').findAll('button').find((b) => b.text() === label)!

const row = (w: Wrapper, title: string) =>
  w.findAll('[data-test="sheet-row"]').find((r) => r.text().startsWith(title))!

const listCalls = () => (getMock.mock.calls as unknown as [string, Record<string, unknown>][])
  .filter(([path]) => path === '/api/campaigns')

beforeEach(() => {
  getMock.mockReset()
  getMock.mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })
})

describe('CampaignFiltersSheet trigger', () => {
  it('is an icon button named Filters when nothing is set', async () => {
    const { wrapper } = await mountSheet()
    expect(trigger(wrapper).attributes('aria-label')).toBe('Filters')
    expect(wrapper.find('[data-test="campaign-filters-phone-count"]').exists()).toBe(false)
  })

  it('counts status with the rest, since the phone bar does not show it', async () => {
    const { wrapper } = await mountSheet({ status: 'Active', campaignTypeIds: ['t1', 't2'], includeArchived: true })
    expect(trigger(wrapper).attributes('aria-label')).toBe('Filters, 3 active')
    expect(wrapper.find('[data-test="campaign-filters-phone-count"]').text()).toBe('3')
  })

  it('opens a bottom sheet', async () => {
    const { wrapper } = await mountSheet()
    const sheet = await open(wrapper)
    expect(sheet.attributes('data-side')).toBe('bottom')
    expect(sheet.find('h2').text()).toBe('Filters')
  })
})

describe('CampaignFiltersSheet draft', () => {
  it('offers the status chips, the applied one pressed', async () => {
    const { wrapper } = await mountSheet({ status: 'Planned' })
    await open(wrapper)
    const labels = wrapper.find('[data-test="sheet-status"]').findAll('button').map((b) => b.text())
    expect(labels).toEqual(['All', 'Draft', 'Planned', 'Active', 'Completed'])
    expect(statusChip(wrapper, 'Planned').attributes('aria-pressed')).toBe('true')
    expect(statusChip(wrapper, 'All').attributes('aria-pressed')).toBe('false')
  })

  it('names the picked values on their rows', async () => {
    const { wrapper } = await mountSheet({ campaignTypeIds: ['t1', 't2'] })
    await open(wrapper)
    expect(row(wrapper, 'Type').text()).toContain('Emergency, Seasonal appeal')
    expect(row(wrapper, 'Tags').text()).toContain('Any')
  })

  it('opens a row in the full-screen picker', async () => {
    const { wrapper } = await mountSheet()
    await open(wrapper)
    await row(wrapper, 'Tags').trigger('click')
    expect(wrapper.find('[data-test="picker"]').attributes('data-title')).toBe('Tags')
  })

  it('holds the run window and the archived switch', async () => {
    const { wrapper } = await mountSheet()
    await open(wrapper)
    expect(wrapper.find('[data-test="sheet-window"]').text()).toContain('Running between')
    expect(wrapper.find('[data-test="sheet-archived"]').text()).toContain('Include archived')
  })

  it('keeps a pick in the sheet until Show campaigns, then fetches once', async () => {
    const { wrapper, store } = await mountSheet()
    await open(wrapper)
    await statusChip(wrapper, 'Active').trigger('click')
    expect(store.status).toBeNull()
    getMock.mockClear()

    await wrapper.find('[data-test="sheet-apply"]').trigger('click')
    await flushPromises()

    expect(store.status).toBe('Active')
    expect(listCalls()).toHaveLength(1)
    expect(wrapper.find('[data-test="sheet"]').exists()).toBe(false)
  })

  it('Clear all empties the sheet, leaving the search alone', async () => {
    const { wrapper, store } = await mountSheet({
      search: 'gaza', status: 'Active', tagIds: ['g1'], from: '2026-01-01', includeArchived: true,
    })
    await open(wrapper)

    await wrapper.find('[data-test="sheet-clear"]').trigger('click')
    expect(statusChip(wrapper, 'All').attributes('aria-pressed')).toBe('true')
    await wrapper.find('[data-test="sheet-apply"]').trigger('click')
    await flushPromises()

    expect(store).toMatchObject({ status: null, tagIds: [], from: null, includeArchived: false, search: 'gaza' })
  })
})
