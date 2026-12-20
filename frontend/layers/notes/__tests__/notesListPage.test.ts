// @vitest-environment nuxt
/**
 * The notes feed page. On a desktop: a grid of figures, a bar with the search,
 * the record and tags, and the Filters popover, and a pager. On a phone, the
 * shape the other lists take: the figures scroll sideways, the bar keeps the
 * search and one Filters button (`NoteFiltersSheet`), New note is the "+" in
 * the topbar, and the feed grows with Load more instead of pages.
 */
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia, type Pinia } from 'pinia'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {}, handleAuthFailure: async () => {} }))

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))
mockNuxtImport('navigateTo', () => vi.fn())
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true, id: { value: 'u1' } }))
const screen = vi.hoisted(() => ({ phone: false }))
mockNuxtImport('useMediaQuery', () => (q: string) => ref(q.includes('767') ? screen.phone : false))

import NotesPage from '~~/layers/notes/pages/notes/index.vue'
import { useNotesListStore } from '~~/layers/notes/stores/useNotesListStore'

const note = (id: string) => ({
  id,
  body: `Note ${id}`,
  author: { id: 'u2', name: 'Amina Yusuf' },
  createdOnUtc: '2026-11-30T09:00:00Z',
  partner: { id: 'p1', name: 'Sahel Water Trust' },
  campaign: null,
  project: null,
  contact: null,
  task: null,
  isIncident: false,
  followUp: null,
  tags: [],
})

const STATS = {
  total: 12,
  retracted: 0,
  byOwnerKind: [
    { id: 'Partner', name: 'Partner', count: 12 },
    { id: 'Campaign', name: 'Campaign', count: 0 },
    { id: 'Project', name: 'Project', count: 0 },
    { id: 'Contact', name: 'Contact', count: 0 },
    { id: 'Task', name: 'Task', count: 0 },
  ],
}

function serve(pages: Record<number, unknown[]>, totalCount: number, pageSize = 5) {
  getMock.mockImplementation((u: string, params: Record<string, unknown> = {}) => {
    if (u.endsWith('/statistics')) return Promise.resolve(STATS)
    if (u !== '/api/notes') return Promise.resolve({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })
    const n = Number(params.pageNumber ?? 1)
    return Promise.resolve({ items: pages[n] ?? [], page: n, pageSize, totalCount, totalPages: Math.ceil(totalCount / pageSize) })
  })
}

const notes = (n: number, from = 0) => Array.from({ length: n }, (_, i) => note(`n${from + i}`))

beforeEach(() => {
  screen.phone = false
  getMock.mockReset()
  serve({ 1: notes(5), 2: notes(5, 5), 3: notes(2, 10) }, 12)
})

afterEach(() => {
  Object.assign(useNotesListStore(useNuxtApp().$pinia as Pinia), {
    search: '', owner: null, authorUserId: null, createdFrom: null, createdTo: null, tagIds: [], pageNumber: 1, pageSize: 5,
  })
})

async function mountList() {
  setActivePinia(createPinia())
  const wrapper = await mountSuspended(NotesPage)
  await flushPromises()
  return wrapper
}

describe('notes list on a desktop', () => {
  it('lays the figures out as a grid', async () => {
    const wrapper = await mountList()
    expect(wrapper.find('[data-testid="notes-stats"]').attributes('data-layout')).toBe('grid')
  })

  it('keeps the record, tags and the Filters popover in the bar', async () => {
    const wrapper = await mountList()
    const bar = wrapper.find('[data-testid="notes-filter-bar"]')
    expect(bar.find('[data-test="note-filters-phone-trigger"]').exists()).toBe(false)
    expect(bar.text()).toContain('Filters')
  })

  it('pages the feed', async () => {
    const wrapper = await mountList()
    expect(wrapper.find('[data-testid="notes-load-more"]').exists()).toBe(false)
  })
})

describe('notes list on a phone', () => {
  beforeEach(() => { screen.phone = true })

  it('turns the figures into a carousel', async () => {
    const wrapper = await mountList()
    const stats = wrapper.find('[data-testid="notes-stats"]')
    expect(stats.attributes('data-layout')).toBe('carousel')
    expect(stats.attributes('aria-label')).toBe('Note figures')
  })

  it('holds only the search and the filters button in the bar', async () => {
    const wrapper = await mountList()
    const bar = wrapper.find('[data-testid="notes-filter-bar"]')
    expect(bar.find('[data-test="note-filters-phone-trigger"]').exists()).toBe(true)
    expect(bar.text()).not.toContain('Filters')
    expect(bar.text()).not.toContain('Any record')
  })

  it('loads the next page under the notes already shown', async () => {
    const wrapper = await mountList()
    expect(wrapper.find('[data-testid="notes-phone-count"]').text()).toBe('Showing 5 of 12 notes')

    await wrapper.find('[data-testid="notes-load-more"]').trigger('click')
    await flushPromises()

    expect(wrapper.text()).toContain('Note n9')
    expect(wrapper.find('[data-testid="notes-phone-count"]').text()).toBe('Showing 10 of 12 notes')
  })

  it('stops offering more on the last page', async () => {
    serve({ 1: notes(3) }, 3)
    const wrapper = await mountList()
    expect(wrapper.find('[data-testid="notes-load-more"]').exists()).toBe(false)
    expect(wrapper.find('[data-testid="notes-phone-count"]').text()).toBe('Showing 3 of 3 notes')
  })

  it('starts from the first page, whatever the desktop pager left', async () => {
    // The page reads the Nuxt app's pinia, not a test one.
    useNotesListStore(useNuxtApp().$pinia as Pinia).pageNumber = 2
    await mountSuspended(NotesPage)
    await flushPromises()
    const firstList = getMock.mock.calls.find(([u]) => u === '/api/notes')!
    expect(firstList[1]).toMatchObject({ pageNumber: 1 })
  })
})

describe('notes list New note action', () => {
  function topbarDock() {
    const el = document.createElement('div')
    el.id = 'app-topbar-actions'
    document.body.appendChild(el)
    return el
  }
  afterEach(() => document.getElementById('app-topbar-actions')?.remove())

  it('is a + in the topbar on a phone', async () => {
    screen.phone = true
    const dock = topbarDock()
    const wrapper = await mountList()
    expect(dock.querySelector('[aria-label="New note"]')).not.toBeNull()
    expect(wrapper.text()).not.toContain('New Note')
    wrapper.unmount()
  })

  it('stays a labelled button in the page on a desktop', async () => {
    const dock = topbarDock()
    const wrapper = await mountList()
    expect(dock.children).toHaveLength(0)
    expect(wrapper.text()).toContain('New Note')
    wrapper.unmount()
  })
})
