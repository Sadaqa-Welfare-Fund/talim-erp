/**
 * The results column of /search, over a real Pinia store and a mocked
 * `useApi().post`. Nuxt UI pieces are stubbed to plain elements.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { defineComponent, h } from 'vue'

const perms = vi.hoisted(() => ({ value: [] as string[] }))
const postMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: (p: string) => perms.value.includes(p) }))
mockNuxtImport('useApi', () => () => ({ post: postMock }))

import SearchResults from '../components/SearchResults.vue'
import SearchResultRow from '../components/SearchResultRow.vue'
import { useSearchStore } from '../stores/useSearchStore'
import type { SearchHit, SearchResponse } from '../types/search'

const ALL_READ = ['srm.access', ...['partners', 'contacts', 'campaigns', 'projects', 'tasks', 'notes', 'documents'].map(r => `srm:${r}.read`)]

function hit(o: Partial<SearchHit> = {}): SearchHit {
  return {
    entityType: 'Projects', entityId: 'j1', title: 'Water tanks for schools', code: 'PRJ-2026-0117', excerpt: null,
    status: 'InProgress', statusDisplayName: 'In Progress',
    parent: { entityType: 'Partners', entityId: 'p1', name: 'Hope Relief Somalia' },
    responsible: { id: 'u1', name: 'Amina Yusuf' }, updatedOnUtc: new Date(Date.now() - 2 * 86_400_000).toISOString(), ...o,
  }
}

function answer(o: Partial<SearchResponse> = {}): SearchResponse {
  return {
    items: [hit(), hit({ entityType: 'Partners', entityId: 'p9', code: null, title: 'Clean Water Initiative', status: 'Active', statusDisplayName: 'Active', parent: null })],
    page: 1, pageSize: 20, totalCount: 43, totalPages: 3,
    facets: { types: [{ key: 'Partners', count: 12 }, { key: 'Projects', count: 31 }], tags: [], countries: [], responsible: [] },
    ignoredTypes: [],
    ...o,
  }
}

const passthrough = (tag: string) => defineComponent({ setup: (_, { slots, attrs }) => () => h(tag, attrs, slots.default?.()) })
const AppPager = defineComponent({
  name: 'AppPager',
  props: { page: Number, rows: Number, totalRecords: Number },
  emits: ['page'],
  setup: (p, { emit }) => () => h('button', { 'data-pager': '', 'data-total': String(p.totalRecords), onClick: () => emit('page', { page: 1, rows: 20 }) }, 'next'),
})
const AppFailedState = defineComponent({ name: 'AppFailedState', props: { title: String }, emits: ['retry'], setup: (p, { emit }) => () => h('div', { 'data-failed': '', onClick: () => emit('retry') }, p.title) })
const AppEmptyState = defineComponent({ name: 'AppEmptyState', props: { title: String, subtitle: String }, setup: p => () => h('div', { 'data-empty': '' }, `${p.title} ${p.subtitle ?? ''}`) })
const AppStatusChip = defineComponent({ name: 'AppStatusChip', props: { label: String }, setup: p => () => h('span', { 'data-status': '' }, p.label) })
const NuxtLink = defineComponent({ name: 'NuxtLink', props: { to: [String, Object] }, setup: (p, { slots }) => () => h('a', { href: typeof p.to === 'string' ? p.to : JSON.stringify(p.to) }, slots.default?.()) })

const stubs = { AppPager, AppFailedState, AppEmptyState, AppStatusChip, NuxtLink, UButton: passthrough('button') }

async function mountResults(res: SearchResponse | Error = answer(), setup?: (s: ReturnType<typeof useSearchStore>) => void) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const store = useSearchStore()
  setup?.(store)
  if (res instanceof Error) postMock.mockRejectedValue(res)
  else postMock.mockResolvedValue(res)
  await store.fetch()
  const w = mount(SearchResults, { global: { plugins: [pinia], stubs } })
  await flushPromises()
  return { w, store }
}

beforeEach(() => {
  perms.value = [...ALL_READ]
  postMock.mockReset()
})

describe('SearchResults — chips', () => {
  it('shows "All N" and a chip per type that answered, with its count', async () => {
    const { w } = await mountResults()
    const chips = w.findAll('[data-testid="search-type-chips"] button').map(b => b.text().replace(/\s+/g, ' '))
    expect(chips).toEqual(['All 43', 'Partners 12', 'Projects 31'])
  })

  it('a chip selects its type (and keeps the others), All clears the selection', async () => {
    const { w, store } = await mountResults()
    const chip = (label: string) => w.findAll('[data-testid="search-type-chips"] button').find(b => b.text().startsWith(label))!
    await chip('Projects').trigger('click')
    await flushPromises()
    expect(store.types).toEqual(['Projects'])
    expect(chip('Projects').attributes('aria-pressed')).toBe('true')
    expect(postMock.mock.calls.at(-1)![1]).toMatchObject({ types: ['Projects'], pageNumber: 1 })

    await chip('Partners').trigger('click')
    await flushPromises()
    expect(store.types).toEqual(['Partners', 'Projects'])

    await chip('All').trigger('click')
    await flushPromises()
    expect(store.types).toEqual([])
  })

  it('offers no chip for a type the reader cannot open', async () => {
    perms.value = ['srm.access', 'srm:projects.read']
    const { w } = await mountResults()
    const chips = w.findAll('[data-testid="search-type-chips"] button').map(b => b.text().replace(/\s+/g, ' '))
    expect(chips).toEqual(['All 43', 'Projects 31'])
  })
})

describe('SearchResults — rows and states', () => {
  it('renders a row per hit and the total', async () => {
    const { w } = await mountResults(answer(), s => { s.q = 'water' })
    expect(w.findAllComponents(SearchResultRow)).toHaveLength(2)
    expect(w.text()).toContain('43 records match')
  })

  it('says which requested types were dropped for lack of access', async () => {
    const { w } = await mountResults(answer({ ignoredTypes: ['Notes', 'Documents'] }))
    expect(w.find('[data-testid="search-ignored"]').text()).toBe('Notes and Documents hidden: no access')
  })

  it('prints a failed first read as failed, with a retry', async () => {
    const { w } = await mountResults(new Error('boom'))
    expect(w.find('[data-failed]').exists()).toBe(true)
    expect(w.find('[data-empty]').exists()).toBe(false)
    postMock.mockResolvedValue(answer())
    await w.find('[data-failed]').trigger('click')
    await flushPromises()
    expect(w.findAllComponents(SearchResultRow)).toHaveLength(2)
  })

  it('says nothing matched, not that nothing exists, when a query or filter is set', async () => {
    const { w } = await mountResults(answer({ items: [], totalCount: 0, totalPages: 0, facets: { types: [], tags: [], countries: [], responsible: [] } }), s => { s.q = 'zzz' })
    expect(w.find('[data-empty]').text()).toContain('No records match')
  })

  it('in browse mode says there are no records yet', async () => {
    const { w } = await mountResults(answer({ items: [], totalCount: 0, totalPages: 0, facets: { types: [], tags: [], countries: [], responsible: [] } }))
    expect(w.find('[data-empty]').text()).toContain('No records yet')
  })
})

describe('SearchResults — sort and paging', () => {
  it('disables Best match without a query and shows the fallback', async () => {
    const { w } = await mountResults()
    const select = w.find<HTMLSelectElement>('select[data-testid="search-sort"]')
    expect(select.element.value).toBe('updated')
    expect(select.find('option[value="relevance"]').attributes('disabled')).toBeDefined()
  })

  it('sorts by update on request', async () => {
    const { w, store } = await mountResults(answer(), s => { s.q = 'water' })
    const select = w.find<HTMLSelectElement>('select[data-testid="search-sort"]')
    expect(select.element.value).toBe('relevance')
    await select.setValue('updated')
    await flushPromises()
    expect(store.sort).toBe('updated')
    expect(postMock.mock.calls.at(-1)![1]).toMatchObject({ q: 'water', sort: 'updated' })
  })

  it('pages through the store, capped at the search depth', async () => {
    const { w } = await mountResults(answer({ totalCount: 4000, totalPages: 200 }))
    const pager = w.find('[data-pager]')
    expect(pager.attributes('data-total')).toBe('1000')
    await pager.trigger('click')
    await flushPromises()
    expect(postMock.mock.calls.at(-1)![1]).toMatchObject({ pageNumber: 2, pageSize: 20 })
  })
})

describe('SearchResultRow', () => {
  function mountRow(h0: SearchHit, q = 'water') {
    return mount(SearchResultRow, { props: { hit: h0, q }, global: { stubs } })
  }

  it('links the title to the record, code bold and the match marked', () => {
    const w = mountRow(hit())
    const title = w.find('[data-testid="search-row-title"]')
    expect(title.attributes('href')).toBe('/projects/j1')
    expect(title.find('b').text()).toBe('PRJ-2026-0117')
    expect(title.find('mark').text()).toBe('Water')
  })

  it('shows status, parent link, responsible and a relative date', () => {
    const w = mountRow(hit())
    expect(w.find('[data-status]').text()).toBe('In Progress')
    const parent = w.find('[data-testid="search-row-parent"]')
    expect(parent.text()).toContain('Hope Relief Somalia')
    expect(parent.attributes('href')).toBe('/partners/p1')
    expect(w.text()).toContain('Amina Yusuf')
    expect(w.text()).toContain('2d ago')
  })

  it('shows a note\'s excerpt, highlighted, and links it to its parent', () => {
    const w = mountRow(hit({ entityType: 'Notes', entityId: 'n1', code: null, title: 'Site visit', excerpt: '…tested water quality…', status: null, statusDisplayName: null }))
    expect(w.find('[data-testid="search-row-title"]').attributes('href')).toBe('/partners/p1')
    const excerpt = w.find('[data-testid="search-row-excerpt"]')
    expect(excerpt.text()).toBe('…tested water quality…')
    expect(excerpt.find('mark').text()).toBe('water')
    expect(w.find('[data-status]').exists()).toBe(false)
  })
})

describe('SearchResults — compact (phone)', () => {
  it('scrolls the type chips sideways and keeps them 36 px tall', async () => {
    const pinia = createPinia()
    setActivePinia(pinia)
    postMock.mockResolvedValue(answer())
    await useSearchStore().fetch()
    const w = mount(SearchResults, { props: { compact: true }, global: { plugins: [pinia], stubs } })
    await flushPromises()
    const chips = w.find('[data-testid="search-type-chips"]')
    expect(chips.classes()).toContain('overflow-x-auto')
    expect(chips.classes()).not.toContain('flex-wrap')
    expect(chips.find('button').classes()).toContain('h-9')
  })
})
