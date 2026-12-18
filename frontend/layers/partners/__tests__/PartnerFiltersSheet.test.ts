// @vitest-environment nuxt
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'
import { flushPromises } from '@vue/test-utils'
import { defineComponent, h } from 'vue'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

const CATALOGUES: Record<string, { id: string, name: string }[]> = {
  partnerStatus: [{ id: 'Draft', name: 'Draft' }, { id: 'Active', name: 'Active' }],
  riskLevel: [{ id: 'Low', name: 'Low' }, { id: 'High', name: 'High' }],
  partnerType: [{ id: 'ngo', name: 'NGO' }],
  country: [{ id: 'jo', name: 'Jordan' }, { id: 'lb', name: 'Lebanon' }],
  language: [], programArea: [], redFlag: [], tag: [],
}
mockNuxtImport('useCataloguesStore', () => () => ({
  ensureLoaded: vi.fn(),
  options: (key: string) => CATALOGUES[key] ?? [],
  optionsForFilter: (key: string) => CATALOGUES[key] ?? [],
  resolve: (key: string, id: string) => CATALOGUES[key]?.find((o) => o.id === id)?.name ?? id,
}))

import PartnerFiltersSheet from '~~/layers/partners/components/PartnerFiltersSheet.vue'
import { usePartnersStore } from '~~/layers/partners/stores/usePartnersStore'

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

type Filters = Partial<Pick<ReturnType<typeof usePartnersStore>,
  'search' | 'status' | 'riskLevel' | 'partnerTypeId' | 'mouSigned' | 'countryIds' | 'sortBy' | 'sortDirection'>>

async function mountSheet(filters: Filters = {}) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const store = usePartnersStore()
  Object.assign(store, filters)
  const wrapper = await mountSuspended(PartnerFiltersSheet, {
    global: { plugins: [pinia], stubs: { USlideover: SlideoverStub, PartnerFilterPicker: PickerStub } },
  })
  return { wrapper, store }
}
type Wrapper = Awaited<ReturnType<typeof mountSheet>>['wrapper']

const trigger = (w: Wrapper) => w.find('[data-test="partner-filters-phone-trigger"]')

async function open(w: Wrapper) {
  await trigger(w).trigger('click')
  await flushPromises()
  return w.find('[data-test="sheet"]')
}

function chip(w: Wrapper, group: string, label: string) {
  return w.find(`[data-test="sheet-${group}"]`).findAll('button').find((b) => b.text() === label)!
}

const row = (w: Wrapper, title: string) =>
  w.findAll('[data-test="sheet-row"]').find((r) => r.text().startsWith(title))!

const listCalls = () => (getMock.mock.calls as unknown as [string, Record<string, unknown>][])
  .filter(([path]) => path === '/api/partners')

beforeEach(() => {
  getMock.mockReset()
  getMock.mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })
})

describe('PartnerFiltersSheet trigger', () => {
  it('is an icon button named Filters when nothing is set', async () => {
    const { wrapper } = await mountSheet()
    expect(trigger(wrapper).attributes('aria-label')).toBe('Filters')
    expect(wrapper.find('[data-test="partner-filters-phone-count"]').exists()).toBe(false)
  })

  it('counts status with the rest, since the phone bar does not show it', async () => {
    const { wrapper } = await mountSheet({ status: 'Active', riskLevel: 'High' })
    expect(trigger(wrapper).attributes('aria-label')).toBe('Filters, 2 active')
    expect(wrapper.find('[data-test="partner-filters-phone-count"]').text()).toBe('2')
  })

  it('opens a bottom sheet', async () => {
    const { wrapper } = await mountSheet()
    const sheet = await open(wrapper)
    expect(sheet.attributes('data-side')).toBe('bottom')
    expect(sheet.find('h2').text()).toBe('Filters')
  })
})

describe('PartnerFiltersSheet draft', () => {
  it('shows the applied filters as pressed chips', async () => {
    const { wrapper } = await mountSheet({ status: 'Active', riskLevel: 'High', mouSigned: false })
    await open(wrapper)
    expect(chip(wrapper, 'status', 'Active').attributes('aria-pressed')).toBe('true')
    expect(chip(wrapper, 'status', 'Draft').attributes('aria-pressed')).toBe('false')
    expect(chip(wrapper, 'risk', 'High').attributes('aria-pressed')).toBe('true')
    expect(chip(wrapper, 'mou', 'No').attributes('aria-pressed')).toBe('true')
  })

  it('keeps a pick in the sheet until Show partners', async () => {
    const { wrapper, store } = await mountSheet()
    await open(wrapper)
    await chip(wrapper, 'status', 'Draft').trigger('click')
    await chip(wrapper, 'risk', 'Low').trigger('click')

    expect(chip(wrapper, 'status', 'Draft').attributes('aria-pressed')).toBe('true')
    expect(store.status).toBeNull()
    expect(listCalls()).toHaveLength(0)
  })

  it('tapping a pressed chip releases it', async () => {
    const { wrapper } = await mountSheet({ riskLevel: 'High' })
    await open(wrapper)
    await chip(wrapper, 'risk', 'High').trigger('click')
    expect(chip(wrapper, 'risk', 'High').attributes('aria-pressed')).toBe('false')
  })

  it('Show partners applies everything with one fetch from page 1 and closes', async () => {
    const { wrapper, store } = await mountSheet()
    await open(wrapper)
    await chip(wrapper, 'status', 'Active').trigger('click')
    await chip(wrapper, 'mou', 'Yes').trigger('click')
    await wrapper.find('[data-test="sheet-apply"]').trigger('click')
    await flushPromises()

    expect(store.status).toBe('Active')
    expect(store.mouSigned).toBe(true)
    expect(listCalls()).toHaveLength(1)
    expect(listCalls()[0]![1]).toMatchObject({ pageNumber: 1, status: 'Active', mouSigned: true })
    expect(wrapper.find('[data-test="sheet"]').exists()).toBe(false)
  })

  it('closing without Show partners throws the picks out', async () => {
    const { wrapper, store } = await mountSheet({ riskLevel: 'High' })
    await open(wrapper)
    await chip(wrapper, 'risk', 'Low').trigger('click')
    wrapper.findComponent(SlideoverStub).vm.$emit('update:open', false)
    await flushPromises()

    expect(store.riskLevel).toBe('High')
    await open(wrapper)
    expect(chip(wrapper, 'risk', 'High').attributes('aria-pressed')).toBe('true')
  })

  it('Clear all empties the sheet and keeps the search', async () => {
    const { wrapper, store } = await mountSheet({ search: 'acme', status: 'Active', countryIds: ['jo'] })
    await open(wrapper)
    await wrapper.find('[data-test="sheet-clear"]').trigger('click')
    expect(chip(wrapper, 'status', 'Active').attributes('aria-pressed')).toBe('false')
    expect(store.status).toBe('Active')

    await wrapper.find('[data-test="sheet-apply"]').trigger('click')
    await flushPromises()
    expect(store.status).toBeNull()
    expect(store.countryIds).toEqual([])
    expect(store.search).toBe('acme')
  })
})

describe('PartnerFiltersSheet field rows', () => {
  it('lists every long field with its current value', async () => {
    const { wrapper } = await mountSheet({ countryIds: ['jo', 'lb'], sortBy: 'name', sortDirection: 'asc' })
    await open(wrapper)
    const titles = wrapper.findAll('[data-test="sheet-row"]').map((r) => r.find('[data-test="sheet-row-title"]').text())
    expect(titles).toEqual(['Partner type', 'Country', 'Language', 'Served area', 'Judged area', 'Red flag', 'Tag', 'Order by'])
    expect(row(wrapper, 'Country').find('[data-test="sheet-row-value"]').text()).toBe('Jordan, Lebanon')
    expect(row(wrapper, 'Partner type').find('[data-test="sheet-row-value"]').text()).toBe('Any')
    expect(row(wrapper, 'Order by').find('[data-test="sheet-row-value"]').text()).toBe('Name (A–Z)')
  })

  it('a row opens its full-screen picker', async () => {
    const { wrapper } = await mountSheet()
    await open(wrapper)
    expect(wrapper.find('[data-test="picker"]').exists()).toBe(false)
    await row(wrapper, 'Country').trigger('click')
    expect(wrapper.find('[data-test="picker"]').attributes('data-title')).toBe('Country')
  })

  it('a pick in the picker lands in the sheet, not the list', async () => {
    const { wrapper, store } = await mountSheet()
    await open(wrapper)
    await row(wrapper, 'Country').trigger('click')
    wrapper.findComponent(PickerStub).vm.$emit('update:modelValue', ['lb'])
    await flushPromises()

    expect(row(wrapper, 'Country').find('[data-test="sheet-row-value"]').text()).toBe('Lebanon')
    expect(store.countryIds).toEqual([])
  })
})
