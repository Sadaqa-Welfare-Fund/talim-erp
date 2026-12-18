// @vitest-environment nuxt
/**
 * The documents list's Filters popover on a desktop. The bar holds the search
 * and the type; everything else sits here: the record, the tags, the uploader
 * and the window. Live-applied, like before — the badge counts what the bar
 * does not show.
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
  optionsForFilter: () => [{ id: 'g1', name: 'Gaza' }, { id: 'g2', name: 'Winter' }],
}))

import DocumentFilters from '~~/layers/documents/components/DocumentFilters.vue'
import { useDocumentsListStore } from '~~/layers/documents/stores/useDocumentsListStore'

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

type Store = ReturnType<typeof useDocumentsListStore>
type Filters = Partial<Pick<Store, 'owner' | 'tagIds' | 'uploadedByUserId' | 'createdFrom' | 'createdTo'>>

async function mountFilters(filters: Filters = {}) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const store = useDocumentsListStore()
  Object.assign(store, filters)
  const wrapper = await mountSuspended(DocumentFilters, {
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

beforeEach(() => {
  getMock.mockReset()
  getMock.mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })
})

describe('DocumentFilters', () => {
  it('holds the record and the tags beside the uploader and the window', async () => {
    const { wrapper } = await mountFilters()
    const popover = await open(wrapper)
    expect(popover.find('[data-test="document-filters-record"]').text()).toContain('Any record')
    expect(popover.find('[data-test="document-filters-tags"]').exists()).toBe(true)
    expect(popover.text()).toContain('Uploaded by')
    expect(popover.text()).toContain('Uploaded between')
  })

  it('counts the record and the tags, which the bar no longer shows', async () => {
    const { wrapper } = await mountFilters({ owner: { kind: 'partner', id: 'p1' }, tagIds: ['g1'], createdTo: '2026-12-31' })
    expect(wrapper.find('[data-test="document-filters-count"]').text()).toBe('3')
  })

  it('shows no count with nothing set', async () => {
    const { wrapper } = await mountFilters()
    expect(wrapper.find('[data-test="document-filters-count"]').exists()).toBe(false)
  })

  it('clears the record and the tags with the rest, leaving the type alone', async () => {
    const { wrapper, store } = await mountFilters({ owner: { kind: 'partner', id: 'p1' }, tagIds: ['g1'], uploadedByUserId: 'u1' })
    store.documentTypeIds = ['t1']
    const popover = await open(wrapper)
    await popover.find('[data-test="document-filters-clear"]').trigger('click')
    await flushPromises()
    expect(store.owner).toBeNull()
    expect(store.tagIds).toEqual([])
    expect(store.uploadedByUserId).toBeNull()
    expect(store.documentTypeIds).toEqual(['t1'])
  })
})
