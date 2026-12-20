// @vitest-environment nuxt
/**
 * The projects list's Filters popover on a desktop: Priority, Country, Type,
 * the run window, Tags and the two closed statuses — everything the bar does
 * not hold. A draft, applied with one fetch. The bar's working status is left
 * alone unless a closed status is picked, which replaces it.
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

import ProjectFilters from '~~/layers/projects/components/ProjectFilters.vue'
import { useProjectsListStore } from '~~/layers/projects/stores/useProjectsListStore'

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

type Store = ReturnType<typeof useProjectsListStore>
type Filters = Partial<Pick<Store, 'status' | 'priority' | 'countryIds' | 'projectTypeIds' | 'tagIds' | 'from' | 'to'>>

async function mountFilters(filters: Filters = {}) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const store = useProjectsListStore()
  Object.assign(store, filters)
  const wrapper = await mountSuspended(ProjectFilters, {
    global: { plugins: [pinia], stubs: { UPopover: PopoverStub } },
  })
  return { wrapper, store }
}
type Wrapper = Awaited<ReturnType<typeof mountFilters>>['wrapper']

async function open(w: Wrapper) {
  await w.find('[data-test="anchor"]').trigger('click')
  await flushPromises()
  return w.find('[data-test="popover"]')
}

const segment = (w: Wrapper, group: string, label: string) =>
  w.find(`[role="group"][aria-label="${group}"]`).findAll('button').find((b) => b.text() === label)!

async function apply(w: Wrapper) {
  await w.find('[data-test="project-filters-apply"]').trigger('click')
  await flushPromises()
}

const listCalls = () => (getMock.mock.calls as unknown as [string, Record<string, unknown>][])
  .filter(([path]) => path === '/api/projects')

beforeEach(() => {
  getMock.mockReset()
  getMock.mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })
})

describe('ProjectFilters', () => {
  it('counts the groups set, the bar\'s working status left out', async () => {
    const { wrapper } = await mountFilters({ status: 'Planned', priority: 'High', tagIds: ['g1'], to: '2026-12-31' })
    expect(wrapper.find('[data-test="project-filters-count"]').text()).toBe('3')
  })

  it('counts a closed status, which only the popover shows', async () => {
    const { wrapper } = await mountFilters({ status: 'Rejected' })
    expect(wrapper.find('[data-test="project-filters-count"]').text()).toBe('1')
  })

  it('holds Priority, Country, Type, Running between, Tags and the closed statuses', async () => {
    const { wrapper } = await mountFilters()
    const text = (await open(wrapper)).text()
    for (const label of ['Priority', 'Country', 'Type', 'Running between', 'Tags', 'Closed without delivery']) {
      expect(text).toContain(label)
    }
    const priorities = wrapper.find('[role="group"][aria-label="Priority"]').findAll('button').map((b) => b.text())
    expect(priorities).toEqual(['Any', 'Low', 'Medium', 'High', 'Urgent'])
    expect(segment(wrapper, 'Priority', 'Any').attributes('aria-pressed')).toBe('true')
  })

  it('applies a priority with one fetch, keeping the bar status', async () => {
    const { wrapper, store } = await mountFilters({ status: 'Planned' })
    await open(wrapper)
    await segment(wrapper, 'Priority', 'Urgent').trigger('click')
    expect(store.priority).toBeNull()
    getMock.mockClear()

    await apply(wrapper)

    expect(listCalls()).toHaveLength(1)
    expect(listCalls()[0]![1]).toMatchObject({ status: 'Planned', priority: 'Urgent', pageNumber: 1 })
    expect(wrapper.find('[data-test="popover"]').exists()).toBe(false)
  })

  it('lets a closed status replace the bar\'s choice', async () => {
    const { wrapper, store } = await mountFilters({ status: 'Planned' })
    await open(wrapper)
    await segment(wrapper, 'Closed statuses', 'Cancelled').trigger('click')

    await apply(wrapper)

    expect(store.status).toBe('Cancelled')
  })
})
