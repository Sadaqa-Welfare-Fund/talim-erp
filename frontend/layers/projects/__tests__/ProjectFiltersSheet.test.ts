// @vitest-environment nuxt
/**
 * The projects list's filters on a phone: a square button in the bar, counting
 * what is set, opening a bottom sheet with every filter — Status (all seven,
 * the closed ones included) and Priority as chips; Country, Type and Tags as
 * rows opening a full-screen picker; the run window as From/To.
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
  country: [{ id: 'c1', name: 'Syria' }, { id: 'c2', name: 'Palestine' }],
  projectType: [{ id: 't1', name: 'Relief' }],
  tag: [{ id: 'g1', name: 'Gaza' }],
}
mockNuxtImport('useCataloguesStore', () => () => ({
  ensureLoaded: vi.fn(),
  options: (key: string) => CATALOGUES[key] ?? [],
  optionsForFilter: (key: string) => CATALOGUES[key] ?? [],
  resolve: (key: string, id: string) => CATALOGUES[key]?.find((o) => o.id === id)?.name ?? id,
}))

import ProjectFiltersSheet from '~~/layers/projects/components/ProjectFiltersSheet.vue'
import { useProjectsListStore } from '~~/layers/projects/stores/useProjectsListStore'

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

type Store = ReturnType<typeof useProjectsListStore>
type Filters = Partial<Pick<Store, 'search' | 'status' | 'priority' | 'countryIds' | 'projectTypeIds' | 'tagIds' | 'from' | 'to'>>

async function mountSheet(filters: Filters = {}) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const store = useProjectsListStore()
  Object.assign(store, filters)
  const wrapper = await mountSuspended(ProjectFiltersSheet, {
    global: { plugins: [pinia], stubs: { USlideover: SlideoverStub, PartnerFilterPicker: PickerStub } },
  })
  return { wrapper, store }
}
type Wrapper = Awaited<ReturnType<typeof mountSheet>>['wrapper']

const trigger = (w: Wrapper) => w.find('[data-test="project-filters-phone-trigger"]')

async function open(w: Wrapper) {
  await trigger(w).trigger('click')
  await flushPromises()
  return w.find('[data-test="sheet"]')
}

const chip = (w: Wrapper, group: string, label: string) =>
  w.find(`[data-test="sheet-${group}"]`).findAll('button').find((b) => b.text() === label)!

const row = (w: Wrapper, title: string) =>
  w.findAll('[data-test="sheet-row"]').find((r) => r.text().startsWith(title))!

const listCalls = () => (getMock.mock.calls as unknown as [string, Record<string, unknown>][])
  .filter(([path]) => path === '/api/projects')

beforeEach(() => {
  getMock.mockReset()
  getMock.mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })
})

describe('ProjectFiltersSheet trigger', () => {
  it('is an icon button named Filters when nothing is set', async () => {
    const { wrapper } = await mountSheet()
    expect(trigger(wrapper).attributes('aria-label')).toBe('Filters')
    expect(wrapper.find('[data-test="project-filters-phone-count"]').exists()).toBe(false)
  })

  it('counts status with the rest, since the phone bar does not show it', async () => {
    const { wrapper } = await mountSheet({ status: 'InProgress', priority: 'Urgent', countryIds: ['c1', 'c2'] })
    expect(trigger(wrapper).attributes('aria-label')).toBe('Filters, 3 active')
    expect(wrapper.find('[data-test="project-filters-phone-count"]').text()).toBe('3')
  })

  it('opens a bottom sheet', async () => {
    const { wrapper } = await mountSheet()
    const sheet = await open(wrapper)
    expect(sheet.attributes('data-side')).toBe('bottom')
    expect(sheet.find('h2').text()).toBe('Filters')
  })
})

describe('ProjectFiltersSheet draft', () => {
  it('offers every status, closed ones included, the applied one pressed', async () => {
    const { wrapper } = await mountSheet({ status: 'Cancelled' })
    await open(wrapper)
    const labels = wrapper.find('[data-test="sheet-status"]').findAll('button').map((b) => b.text())
    expect(labels).toEqual(['All', 'Draft', 'Proposal', 'Planned', 'In progress', 'Completed', 'Rejected', 'Cancelled'])
    expect(chip(wrapper, 'status', 'Cancelled').attributes('aria-pressed')).toBe('true')
  })

  it('offers the four priorities, tapping the picked one again to clear it', async () => {
    const { wrapper } = await mountSheet({ priority: 'High' })
    await open(wrapper)
    const labels = wrapper.find('[data-test="sheet-priority"]').findAll('button').map((b) => b.text())
    expect(labels).toEqual(['Low', 'Medium', 'High', 'Urgent'])
    expect(chip(wrapper, 'priority', 'High').attributes('aria-pressed')).toBe('true')

    await chip(wrapper, 'priority', 'High').trigger('click')
    expect(chip(wrapper, 'priority', 'High').attributes('aria-pressed')).toBe('false')
  })

  it('names the picked values on their rows', async () => {
    const { wrapper } = await mountSheet({ countryIds: ['c1', 'c2'] })
    await open(wrapper)
    expect(row(wrapper, 'Country').text()).toContain('Syria, Palestine')
    expect(row(wrapper, 'Type').text()).toContain('Any')
    expect(row(wrapper, 'Tags').text()).toContain('Any')
  })

  it('opens a row in the full-screen picker', async () => {
    const { wrapper } = await mountSheet()
    await open(wrapper)
    await row(wrapper, 'Country').trigger('click')
    expect(wrapper.find('[data-test="picker"]').attributes('data-title')).toBe('Country')
  })

  it('holds the run window', async () => {
    const { wrapper } = await mountSheet()
    await open(wrapper)
    expect(wrapper.find('[data-test="sheet-window"]').text()).toContain('Running between')
  })

  it('keeps a pick in the sheet until Show projects, then fetches once', async () => {
    const { wrapper, store } = await mountSheet()
    await open(wrapper)
    await chip(wrapper, 'status', 'In progress').trigger('click')
    expect(store.status).toBeNull()
    getMock.mockClear()

    await wrapper.find('[data-test="sheet-apply"]').trigger('click')
    await flushPromises()

    expect(store.status).toBe('InProgress')
    expect(listCalls()).toHaveLength(1)
    expect(wrapper.find('[data-test="sheet"]').exists()).toBe(false)
  })

  it('Clear all empties the sheet, leaving the search alone', async () => {
    const { wrapper, store } = await mountSheet({
      search: 'idlib', status: 'Planned', priority: 'Low', tagIds: ['g1'], from: '2026-01-01',
    })
    await open(wrapper)

    await wrapper.find('[data-test="sheet-clear"]').trigger('click')
    expect(chip(wrapper, 'status', 'All').attributes('aria-pressed')).toBe('true')
    await wrapper.find('[data-test="sheet-apply"]').trigger('click')
    await flushPromises()

    expect(store).toMatchObject({ status: null, priority: null, tagIds: [], from: null, search: 'idlib' })
  })
})
