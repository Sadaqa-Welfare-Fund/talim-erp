/**
 * The phone's filters: a summary button opening a bottom sheet with the same
 * tree editor, stacked, on a DRAFT; "Show records" applies it with one fetch,
 * "Clear all" empties the draft, closing any other way throws it out.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { defineComponent, h } from 'vue'

const postMock = vi.hoisted(() => vi.fn())
const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true }))
mockNuxtImport('useApi', () => () => ({ post: postMock, get: getMock }))

import SearchFiltersSheet from '../components/SearchFiltersSheet.vue'
import { SEARCH_ROUTES } from '../constants/search-routes'
import { useSearchStore } from '../stores/useSearchStore'
import type { SearchFilter } from '../types/search'
import { FIELDS } from './fixtures/search-fields'

const USlideover = defineComponent({
  name: 'USlideover',
  props: { open: Boolean, title: String, side: String, ui: Object },
  emits: ['update:open'],
  setup: (p, { slots }) => () => h('div', [
    slots.default?.(),
    p.open ? h('section', { 'data-sheet': '', 'data-side': p.side, 'data-content': (p.ui as { content?: string } | undefined)?.content }, [h('h2', p.title), slots.body?.(), slots.footer?.()]) : null,
  ]),
})
const UButton = defineComponent({
  name: 'UButton',
  props: { label: String },
  setup: (p, { attrs, slots }) => () => h('button', { type: 'button', ...attrs }, slots.default?.() ?? p.label),
})
const SearchFilterTree = defineComponent({
  name: 'SearchFilterTree',
  props: { filter: Object, types: Array, stacked: Boolean },
  emits: ['update:filter'],
  setup: p => () => h('div', { 'data-tree': JSON.stringify(p.filter ?? null), 'data-stacked': String(p.stacked) }),
})

const TAG: SearchFilter = { match: 'all', conditions: [{ field: 'tag', operator: 'in', values: ['t1'] }] }
const EMPTY = { items: [], page: 1, pageSize: 20, totalCount: 7, totalPages: 1, facets: { types: [], tags: [], countries: [], responsible: [] }, ignoredTypes: [] }

async function mountSheet(filter: SearchFilter | null = null) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const store = useSearchStore()
  store.filter = filter
  store.rememberLabels({ t1: 'WASH' })
  const w = mount(SearchFiltersSheet, { global: { plugins: [pinia], stubs: { USlideover, UButton, SearchFilterTree } } })
  await flushPromises()
  return { w, store }
}

const open = async (w: Awaited<ReturnType<typeof mountSheet>>['w']) => {
  await w.find('[data-testid="search-filters-trigger"]').trigger('click')
}
const tree = (w: Awaited<ReturnType<typeof mountSheet>>['w']) => w.findComponent(SearchFilterTree)

beforeEach(() => {
  postMock.mockReset().mockResolvedValue(EMPTY)
  getMock.mockReset().mockImplementation((url: string) => Promise.resolve(url === SEARCH_ROUTES.fields ? FIELDS : {}))
})

describe('SearchFiltersSheet', () => {
  it('summarises the applied filters on its button', async () => {
    const { w } = await mountSheet(TAG)
    const trigger = w.find('[data-testid="search-filters-trigger"]')
    expect(trigger.text()).toContain('1 filter, match all')
    expect(trigger.text()).toContain('Tag includes WASH')
    const none = (await mountSheet(null)).w.find('[data-testid="search-filters-trigger"]')
    expect(none.text()).toContain('Add filters')
  })

  it('opens a bottom sheet holding the tree, stacked, on a copy of the filter', async () => {
    const { w } = await mountSheet(TAG)
    expect(w.find('[data-sheet]').exists()).toBe(false)
    await open(w)
    const sheet = w.find('[data-sheet]')
    expect(sheet.attributes('data-side')).toBe('bottom')
    expect(sheet.attributes('data-content')).toBe('max-h-[90dvh]')
    expect(tree(w).props('stacked')).toBe(true)
    expect(tree(w).props('filter')).toEqual(TAG)
  })

  it('applies the draft with one fetch and closes', async () => {
    const { w, store } = await mountSheet()
    await open(w)
    tree(w).vm.$emit('update:filter', TAG)
    await flushPromises()
    expect(postMock).not.toHaveBeenCalled()
    await w.find('[data-testid="search-filters-apply"]').trigger('click')
    await flushPromises()
    expect(store.filter).toEqual(TAG)
    expect(postMock).toHaveBeenCalledTimes(1)
    expect(postMock.mock.calls[0]![1]).toMatchObject({ filter: TAG, pageNumber: 1 })
    expect(w.find('[data-sheet]').exists()).toBe(false)
  })

  it('clears the draft, and applying that removes the filter', async () => {
    const { w, store } = await mountSheet(TAG)
    await open(w)
    await w.find('[data-testid="search-filters-clear"]').trigger('click')
    expect(tree(w).props('filter')).toBeNull()
    await w.find('[data-testid="search-filters-apply"]').trigger('click')
    await flushPromises()
    expect(store.filter).toBeNull()
    expect(postMock.mock.calls[0]![1]).not.toHaveProperty('filter')
  })

  it('throws the draft out when closed without applying', async () => {
    const { w, store } = await mountSheet(TAG)
    await open(w)
    tree(w).vm.$emit('update:filter', null)
    await flushPromises()
    w.findComponent(USlideover).vm.$emit('update:open', false)
    await flushPromises()
    expect(store.filter).toEqual(TAG)
    expect(postMock).not.toHaveBeenCalled()
    await open(w)
    expect(tree(w).props('filter')).toEqual(TAG)
  })
})
