// @vitest-environment nuxt
/**
 * The contacts list's filters on a phone: a square button in the bar, counting
 * what is set, opening a bottom sheet with every filter — Status included, as
 * chips; Country, Language and Tags as rows opening a full-screen picker.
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
  country: [{ id: 'jo', name: 'Jordan' }, { id: 'lb', name: 'Lebanon' }],
  language: [{ id: 'ar', name: 'Arabic' }],
  tag: [],
}
mockNuxtImport('useCataloguesStore', () => () => ({
  ensureLoaded: vi.fn(),
  options: (key: string) => CATALOGUES[key] ?? [],
  optionsForFilter: (key: string) => CATALOGUES[key] ?? [],
  resolve: (key: string, id: string) => CATALOGUES[key]?.find((o) => o.id === id)?.name ?? id,
}))

import ContactFiltersSheet from '~~/layers/contacts/components/ContactFiltersSheet.vue'
import { useContactsListStore } from '~~/layers/contacts/stores/useContactsListStore'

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

type Filters = Partial<Pick<ReturnType<typeof useContactsListStore>, 'search' | 'isActive' | 'countryIds' | 'languageIds' | 'tagIds'>>

async function mountSheet(filters: Filters = {}) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const store = useContactsListStore()
  Object.assign(store, filters)
  const wrapper = await mountSuspended(ContactFiltersSheet, {
    global: { plugins: [pinia], stubs: { USlideover: SlideoverStub, PartnerFilterPicker: PickerStub } },
  })
  return { wrapper, store }
}
type Wrapper = Awaited<ReturnType<typeof mountSheet>>['wrapper']

const trigger = (w: Wrapper) => w.find('[data-test="contact-filters-phone-trigger"]')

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
  .filter(([path]) => path === '/api/contacts')

beforeEach(() => {
  getMock.mockReset()
  getMock.mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })
})

describe('ContactFiltersSheet trigger', () => {
  it('is an icon button named Filters when nothing is set', async () => {
    const { wrapper } = await mountSheet()
    expect(trigger(wrapper).attributes('aria-label')).toBe('Filters')
    expect(wrapper.find('[data-test="contact-filters-phone-count"]').exists()).toBe(false)
  })

  it('counts status with the rest, since the phone bar does not show it', async () => {
    const { wrapper } = await mountSheet({ isActive: false, countryIds: ['jo', 'lb'] })
    expect(trigger(wrapper).attributes('aria-label')).toBe('Filters, 2 active')
    expect(wrapper.find('[data-test="contact-filters-phone-count"]').text()).toBe('2')
  })

  it('opens a bottom sheet', async () => {
    const { wrapper } = await mountSheet()
    const sheet = await open(wrapper)
    expect(sheet.attributes('data-side')).toBe('bottom')
    expect(sheet.find('h2').text()).toBe('Filters')
  })
})

describe('ContactFiltersSheet draft', () => {
  it('shows the applied status as the pressed chip', async () => {
    const { wrapper } = await mountSheet({ isActive: false })
    await open(wrapper)
    expect(statusChip(wrapper, 'Inactive').attributes('aria-pressed')).toBe('true')
    expect(statusChip(wrapper, 'All').attributes('aria-pressed')).toBe('false')
  })

  it('names the picked values on their rows', async () => {
    const { wrapper } = await mountSheet({ countryIds: ['jo', 'lb'] })
    await open(wrapper)
    expect(row(wrapper, 'Country').text()).toContain('Jordan, Lebanon')
    expect(row(wrapper, 'Language').text()).toContain('Any')
    expect(row(wrapper, 'Tags').exists()).toBe(true)
  })

  it('opens a row in the full-screen picker', async () => {
    const { wrapper } = await mountSheet()
    await open(wrapper)
    await row(wrapper, 'Language').trigger('click')
    expect(wrapper.find('[data-test="picker"]').attributes('data-title')).toBe('Language')
  })

  it('keeps a pick in the sheet until Show contacts, then fetches once', async () => {
    const { wrapper, store } = await mountSheet()
    await open(wrapper)
    await statusChip(wrapper, 'Inactive').trigger('click')
    expect(store.isActive).toBe(true)
    getMock.mockClear()

    await wrapper.find('[data-test="sheet-apply"]').trigger('click')
    await flushPromises()

    expect(store.isActive).toBe(false)
    expect(listCalls()).toHaveLength(1)
    expect(wrapper.find('[data-test="sheet"]').exists()).toBe(false)
  })

  it('Clear all resets the sheet to Active, leaving the search alone', async () => {
    const { wrapper, store } = await mountSheet({ search: 'rania', isActive: undefined, countryIds: ['jo'] })
    await open(wrapper)

    await wrapper.find('[data-test="sheet-clear"]').trigger('click')
    expect(statusChip(wrapper, 'Active').attributes('aria-pressed')).toBe('true')
    await wrapper.find('[data-test="sheet-apply"]').trigger('click')
    await flushPromises()

    expect(store.isActive).toBe(true)
    expect(store.countryIds).toEqual([])
    expect(store.search).toBe('rania')
  })
})
