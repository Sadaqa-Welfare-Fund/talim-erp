import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { defineComponent, h } from 'vue'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true }))
mockNuxtImport('useApi', () => () => ({ get: getMock, post: vi.fn() }))

import SearchFilterTree from '../components/SearchFilterTree.vue'
import { SEARCH_ROUTES } from '../constants/search-routes'
import { useSearchStore } from '../stores/useSearchStore'
import type { SearchFilter } from '../types/search'
import { FIELDS } from './fixtures/search-fields'

const UPopover = defineComponent({
  name: 'UPopover',
  props: { open: { type: Boolean, default: false } },
  emits: ['update:open'],
  setup: (p, { slots }) => () => h('div', { 'data-popover': String(p.open) }, [slots.anchor?.(), p.open ? slots.content?.() : null]),
})
const UButton = defineComponent({
  name: 'UButton',
  props: { label: String, disabled: Boolean },
  setup: (p, { attrs }) => () => h('button', { type: 'button', ...attrs, disabled: p.disabled || undefined }, p.label),
})
const SearchAddFilterPopover = defineComponent({
  name: 'SearchAddFilterPopover',
  props: { filter: Object, initialTarget: [String, Number], types: Array },
  emits: ['apply', 'cancel'],
  setup: p => () => h('div', { 'data-add': String(p.initialTarget) }),
})

const FILTER: SearchFilter = {
  match: 'all',
  conditions: [
    { field: 'status', operator: 'in', values: ['Active', 'Draft'] },
    { field: 'tag', operator: 'in', values: ['t1'] },
    { group: { match: 'any', conditions: [{ field: 'country', operator: 'in', values: ['c1'] }, { field: 'responsible', operator: 'in', values: ['me'] }] } },
  ],
}

async function mountTree(filter: SearchFilter | null = FILTER): Promise<ReturnType<typeof mount>> {
  const pinia = createPinia()
  setActivePinia(pinia)
  useSearchStore().rememberLabels({ t1: 'WASH', c1: 'Kenya' })
  const w = mount(SearchFilterTree, {
    props: { filter, types: [] },
    global: { plugins: [pinia], stubs: { UPopover, SearchAddFilterPopover, UButton } },
  })
  await flushPromises()
  return w
}

const lastFilter = (w: Awaited<ReturnType<typeof mountTree>>) => w.emitted('update:filter')!.at(-1)![0] as SearchFilter | null

beforeEach(() => {
  getMock.mockReset().mockImplementation((url: string) => Promise.resolve(url === SEARCH_ROUTES.fields ? FIELDS : {}))
})

describe('SearchFilterTree', () => {
  it('renders each condition with its connector, operator and value chips, and the group', async () => {
    const w = await mountTree()
    // Text without whitespace: the template packs its spans tight.
    const squash = (t: string) => t.replace(/\s+/g, '')
    const rows = w.findAll('[data-testid="filter-row"]').map(r => squash(r.text()))
    expect(rows[0]).toBe(squash('Where Status is any of Active or Draft'))
    expect(rows[1]).toBe(squash('and Tag is any of WASH'))
    expect(rows[2]).toBe(squash('Where Country is any of Kenya'))
    expect(rows[3]).toBe(squash('or Responsible is any of Me'))
    expect(w.find('[data-testid="filter-group"]').text()).toContain('Group: match')
  })

  it('reads the tree as a sentence', async () => {
    const w = await mountTree()
    expect(w.find('[data-testid="filter-reads-as"]').text()).toContain('Status is Active or Draft and tag includes WASH and ( country is Kenya or responsible is me )')
  })

  it('removes a condition, and a whole group', async () => {
    const w = await mountTree()
    await w.find('button[aria-label="Remove tag filter"]').trigger('click')
    expect(lastFilter(w)?.conditions).toHaveLength(2)
    await w.find('button[aria-label="Remove group"]').trigger('click')
    expect(lastFilter(w)?.conditions).toEqual([FILTER.conditions[0], FILTER.conditions[1]])
  })

  it('switches the main filters and the group between all and any', async () => {
    const w = await mountTree()
    await w.find('[aria-label="How filters combine"] button[aria-pressed="false"]').trigger('click')
    expect(lastFilter(w)?.match).toBe('any')
    await w.find('[aria-label="How this group combines"] button[aria-pressed="false"]').trigger('click')
    expect((lastFilter(w)?.conditions[2] as { group: SearchFilter }).group.match).toBe('all')
  })

  it('opens Add filter for the main filters, and Add group for a new group', async () => {
    const w = await mountTree()
    await w.find('[data-testid="filter-add"]').trigger('click')
    expect(w.find('[data-popover]').attributes('data-popover')).toBe('true')
    expect(w.find('[data-add]').attributes('data-add')).toBe('main')
    w.findComponent(SearchAddFilterPopover).vm.$emit('cancel')
    await flushPromises()
    await w.find('[data-testid="filter-add-group"]').trigger('click')
    expect(w.find('[data-add]').attributes('data-add')).toBe('new')
  })

  it('applies what the popover adds and closes it', async () => {
    const w = await mountTree(null)
    await w.find('[data-testid="filter-add"]').trigger('click')
    const next: SearchFilter = { match: 'all', conditions: [{ field: 'tag', operator: 'in', values: ['t2'] }] }
    w.findComponent(SearchAddFilterPopover).vm.$emit('apply', next, { t2: 'Education' })
    await flushPromises()
    expect(lastFilter(w)).toEqual(next)
    expect(useSearchStore().labels.t2).toBe('Education')
    expect(w.find('[data-popover]').attributes('data-popover')).toBe('false')
  })

  it('disables adding at 20 conditions', async () => {
    const full: SearchFilter = { match: 'all', conditions: Array.from({ length: 20 }, (_, i) => ({ field: 'tag', operator: 'notIn', values: [`t${i}`] })) }
    const w = await mountTree(full)
    expect(w.find('[data-testid="filter-add"]').attributes('disabled')).toBeDefined()
    expect(w.find('[data-testid="filter-add-group"]').attributes('disabled')).toBeDefined()
  })

  it('without a filter, offers only the way to add one', async () => {
    const w = await mountTree(null)
    expect(w.findAll('[data-testid="filter-row"]')).toHaveLength(0)
    expect(w.find('[data-testid="filter-reads-as"]').exists()).toBe(false)
    expect(w.find('[data-testid="filter-add"]').exists()).toBe(true)
  })
})
