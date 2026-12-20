/**
 * The palette is mounted with a UModal stand-in that renders its `content`
 * slot inline while open (the real modal portals it to `document.body`) and
 * records whether it was asked to go full-screen. Everything the palette reads
 * from Nuxt is mocked with `mockNuxtImport`; the stores are real Pinia stores
 * over a mocked `useApi`, dispatched by URL.
 */
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { defineComponent, h, nextTick, ref } from 'vue'

const perms = vi.hoisted(() => ({ value: [] as string[] }))
const screen = vi.hoisted(() => ({ phone: false }))
const getMock = vi.hoisted(() => vi.fn())
const navigateToMock = vi.hoisted(() => vi.fn())

mockNuxtImport('useMyAccess', () => () => ({ hasPermission: (p: string) => perms.value.includes(p) }))
mockNuxtImport('useApi', () => () => ({ get: getMock }))
mockNuxtImport('navigateTo', () => navigateToMock)
mockNuxtImport('useMediaQuery', () => (q: string) => ref(q.includes('767') ? screen.phone : false))

import SearchPalette from '../components/SearchPalette.vue'
import { SEARCH_ROUTES } from '../constants/search-routes'
import { encodeSearchFilter, tagFilter } from '../utils/search-url'
import type { QuickSearchResponse, SearchHit } from '../types/search'

const ALL_READ = ['srm.access', ...['partners', 'contacts', 'campaigns', 'projects', 'tasks', 'notes', 'documents', 'catalogues'].map(r => `srm:${r}.read`)]

function hit(overrides: Partial<SearchHit> = {}): SearchHit {
  return {
    entityType: 'Partners',
    entityId: 'p1',
    title: 'Clean Water Initiative',
    code: null,
    excerpt: null,
    status: 'Active',
    statusDisplayName: 'Active',
    parent: null,
    responsible: null,
    updatedOnUtc: '2026-11-30T10:12:00+00:00',
    ...overrides,
  }
}

/** The server's answer; like the real endpoint, a `types` limiter keeps only those groups. */
function quick(params: { types?: string } = {}): QuickSearchResponse {
  const groups: QuickSearchResponse['groups'] = [
    { entityType: 'Partners', count: 12, items: [hit(), hit({ entityId: 'p2', title: 'Delta Water Trust', statusDisplayName: 'Draft' })] },
    { entityType: 'Projects', count: 3, items: [hit({ entityType: 'Projects', entityId: 'j1', code: 'PRJ-2026-0142', title: 'Water tanks', statusDisplayName: 'In progress' })] },
  ]
  const only = params.types?.split(',')
  const kept = only ? groups.filter(g => only.includes(g.entityType)) : groups
  return { groups: kept, total: kept.reduce((n, g) => n + g.count, 0) }
}

const TAGS = [
  { id: 't1', name: 'Wäter rights', code: null },
  { id: 't2', name: 'WASH', code: null },
  { id: 't3', name: 'Education', code: null },
]

const UModal = defineComponent({
  name: 'UModal',
  props: { open: { type: Boolean, default: false }, fullscreen: { type: Boolean, default: false } },
  emits: ['update:open'],
  setup: (props, { slots }) => () =>
    h('div', { 'data-modal': '', 'data-fullscreen': String(props.fullscreen) }, props.open ? slots.content?.() : []),
})
const UKbd = defineComponent({ name: 'UKbd', props: { value: { type: String, default: '' } }, setup: (p, { slots }) => () => h('kbd', slots.default?.() ?? p.value) })

const UButton = defineComponent({
  name: 'UButton',
  setup: (_, { slots, attrs }) => () => h('button', { type: 'button', ...attrs }, slots.default?.()),
})

function mountPalette() {
  const pinia = createPinia()
  setActivePinia(pinia)
  return mount(SearchPalette, {
    props: { open: true },
    global: { plugins: [pinia], stubs: { UModal, UKbd, UButton } },
    attachTo: document.body,
  })
}

async function settle() {
  await vi.advanceTimersByTimeAsync(200)
  await nextTick()
}

async function search(w: ReturnType<typeof mountPalette>, q: string) {
  await w.find('input[role="combobox"]').setValue(q)
  await settle()
}

const options = (w: ReturnType<typeof mountPalette>) => w.findAll('[role="option"]')

beforeEach(() => {
  vi.useFakeTimers()
  perms.value = [...ALL_READ]
  screen.phone = false
  navigateToMock.mockReset()
  getMock.mockReset()
  getMock.mockImplementation((url: string, params?: { types?: string }) =>
    Promise.resolve(url === SEARCH_ROUTES.quick ? quick(params) : { tag: TAGS }),
  )
})

afterEach(() => {
  vi.useRealTimers()
  document.body.innerHTML = ''
})

describe('SearchPalette — results', () => {
  it('renders a group per type with its count, the code bold and the match marked', async () => {
    const w = mountPalette()
    await search(w, 'water')

    const groups = w.findAll('[role="group"]')
    expect(groups.map(g => g.attributes('aria-label'))).toEqual(expect.arrayContaining(['Partners', 'Projects']))
    const partners = groups.find(g => g.attributes('aria-label') === 'Partners')!
    expect(partners.text()).toContain('12')
    expect(partners.findAll('[role="option"]')).toHaveLength(2)

    const project = w.findAll('[role="option"]').find(o => o.text().includes('PRJ-2026-0142'))!
    expect(project.find('b').text()).toBe('PRJ-2026-0142')
    expect(project.find('mark').text()).toBe('Water')
    expect(project.text()).toContain('In progress')
  })

  it('opens the highlighted hit on Enter, through searchHitLink, and closes', async () => {
    const w = mountPalette()
    await search(w, 'water')
    const input = w.find('input[role="combobox"]')

    await input.trigger('keydown', { key: 'ArrowDown' })
    expect(input.attributes('aria-activedescendant')).toBe(options(w)[1]!.attributes('id'))
    expect(options(w)[1]!.attributes('aria-selected')).toBe('true')

    await input.trigger('keydown', { key: 'Enter' })
    expect(navigateToMock).toHaveBeenCalledWith('/partners/p2')
    expect(w.emitted('update:open')?.at(-1)).toEqual([false])
  })

  it('wraps from the first option up to the last', async () => {
    const w = mountPalette()
    await search(w, 'water')
    const input = w.find('input[role="combobox"]')
    await input.trigger('keydown', { key: 'ArrowUp' })
    const last = options(w).at(-1)!
    expect(input.attributes('aria-activedescendant')).toBe(last.attributes('id'))
  })

  it('opens the query in the search page on Shift+Enter', async () => {
    const w = mountPalette()
    await search(w, 'water')
    await w.find('input[role="combobox"]').trigger('keydown', { key: 'Enter', shiftKey: true })
    expect(navigateToMock).toHaveBeenCalledWith({ path: '/search', query: { q: 'water' } })
  })

  it('offers the search page as an action, too', async () => {
    const w = mountPalette()
    await search(w, 'water')
    const action = options(w).find(o => o.text().includes('Open “water” in search page'))!
    await action.trigger('click')
    expect(navigateToMock).toHaveBeenCalledWith({ path: '/search', query: { q: 'water' } })
  })

  it('opens a hit on click', async () => {
    const w = mountPalette()
    await search(w, 'water')
    await options(w).find(o => o.text().includes('PRJ-2026-0142'))!.trigger('click')
    expect(navigateToMock).toHaveBeenCalledWith('/projects/j1')
  })

  it('says a failed search failed, not that nothing matched', async () => {
    getMock.mockImplementation((url: string) =>
      url === SEARCH_ROUTES.quick ? Promise.reject(new Error('boom')) : Promise.resolve({ tag: [] }),
    )
    const w = mountPalette()
    await search(w, 'water')
    expect(w.text()).toContain('Search failed')
    expect(w.text()).not.toContain('No records match')
  })
})

describe('SearchPalette — type limiter', () => {
  it('offers only the types the reader can read', async () => {
    perms.value = ['srm.access', 'srm:partners.read', 'srm:notes.manage']
    const w = mountPalette()
    const chips = w.findAll('button[aria-pressed]').map(b => b.text())
    expect(chips).toEqual(['Partners', 'Notes'])
  })

  it('sends the chosen types and shows only their groups', async () => {
    const w = mountPalette()
    await search(w, 'water')
    await w.findAll('button[aria-pressed]').find(b => b.text().startsWith('Projects'))!.trigger('click')
    await settle()

    expect(getMock.mock.calls.filter(c => c[0] === SEARCH_ROUTES.quick).at(-1)![1]).toEqual({ q: 'water', perType: 5, types: 'Projects' })
    expect(w.findAll('[role="group"]').map(g => g.attributes('aria-label'))).not.toContain('Partners')
  })

  it('carries the limiter to the search page', async () => {
    const w = mountPalette()
    await search(w, 'water')
    await w.findAll('button[aria-pressed]').find(b => b.text().startsWith('Projects'))!.trigger('click')
    await settle()
    await w.find('input[role="combobox"]').trigger('keydown', { key: 'Enter', shiftKey: true })
    expect(navigateToMock).toHaveBeenCalledWith({ path: '/search', query: { q: 'water', types: 'Projects' } })
  })

  it('cycles a single type with Tab', async () => {
    perms.value = ['srm.access', 'srm:partners.read', 'srm:projects.read']
    const w = mountPalette()
    const input = w.find('input[role="combobox"]')
    const pressed = () => w.findAll('button[aria-pressed="true"]').map(b => b.text())

    await input.trigger('keydown', { key: 'Tab' })
    expect(pressed()).toEqual(['Partners'])
    await input.trigger('keydown', { key: 'Tab' })
    expect(pressed()).toEqual(['Projects'])
    await input.trigger('keydown', { key: 'Tab' })
    expect(pressed()).toEqual([])
  })
})

describe('SearchPalette — tags', () => {
  it('suggests matching tags, accent-insensitively, and opens the search page filtered by one', async () => {
    const w = mountPalette()
    await search(w, 'water')

    const group = w.findAll('[role="group"]').find(g => g.attributes('aria-label') === 'Tags')!
    expect(group.exists()).toBe(true)
    expect(group.text()).toContain('Wäter rights')
    expect(group.text()).not.toContain('Education')

    await group.find('[role="option"]').trigger('click')
    expect(navigateToMock).toHaveBeenCalledWith({ path: '/search', query: { filter: encodeSearchFilter(tagFilter('t1')) } })
  })

  it('is absent without catalogue read, and never loads the catalogue', async () => {
    perms.value = ALL_READ.filter(p => p !== 'srm:catalogues.read')
    const w = mountPalette()
    await search(w, 'water')
    expect(w.findAll('[role="group"]').map(g => g.attributes('aria-label'))).not.toContain('Tags')
    expect(getMock.mock.calls.some(c => c[0] !== SEARCH_ROUTES.quick)).toBe(false)
  })
})

describe('SearchPalette — empty state', () => {
  it('shows the type chips and a way to the search page, and never calls the server', async () => {
    const w = mountPalette()
    await settle()
    expect(w.findAll('button[aria-pressed]').length).toBe(7)
    expect(w.text()).toContain('Search page with filters')
    expect(getMock.mock.calls.some(c => c[0] === SEARCH_ROUTES.quick)).toBe(false)

    await w.find('input[role="combobox"]').trigger('keydown', { key: 'Enter', shiftKey: true })
    expect(navigateToMock).toHaveBeenCalledWith({ path: '/search', query: {} })
  })
})

describe('SearchPalette — phone', () => {
  it('goes full-screen, with type counts and a "see all" call to action', async () => {
    screen.phone = true
    const w = mountPalette()
    await search(w, 'water')

    expect(w.find('[data-modal]').attributes('data-fullscreen')).toBe('true')
    const chips = w.findAll('button[aria-pressed]').map(b => b.text().replace(/\s+/g, ' '))
    expect(chips).toEqual(expect.arrayContaining(['All 15', 'Partners 12', 'Projects 3']))

    const cta = w.findAll('button').find(b => b.text().includes('See all 15 results and filter'))!
    await cta.trigger('click')
    expect(navigateToMock).toHaveBeenCalledWith({ path: '/search', query: { q: 'water' } })
  })

  it('limits to one type at a time from the chips', async () => {
    screen.phone = true
    const w = mountPalette()
    await search(w, 'water')
    await w.findAll('button[aria-pressed]').find(b => b.text().startsWith('Projects'))!.trigger('click')
    await settle()
    const pressed = w.findAll('button[aria-pressed="true"]').map(b => b.text().replace(/\s+/g, ' '))
    expect(pressed).toEqual(['Projects 3'])
  })
})

describe('SearchPalette — fix round 1', () => {
  it('caps the field at the backend limit of 200 characters', () => {
    const w = mountPalette()
    expect(w.find('input[role="combobox"]').attributes('maxlength')).toBe('200')
  })

  it('sends Enter to the search page while the hits on screen belong to an older query', async () => {
    const w = mountPalette()
    await search(w, 'wa')
    const input = w.find('input[role="combobox"]')
    await input.setValue('water')
    await input.trigger('keydown', { key: 'Enter' })
    expect(navigateToMock).toHaveBeenCalledWith({ path: '/search', query: { q: 'water' } })
    expect(navigateToMock).not.toHaveBeenCalledWith('/partners/p1')
  })

  it('ignores Enter that confirms an IME composition', async () => {
    const w = mountPalette()
    await search(w, 'water')
    await w.find('input[role="combobox"]').trigger('keydown', { key: 'Enter', isComposing: true })
    expect(navigateToMock).not.toHaveBeenCalled()
  })

  it('names the limited types when nothing of them matches', async () => {
    perms.value = [...ALL_READ]
    const w = mountPalette()
    await search(w, 'water')
    await w.findAll('button[aria-pressed]').find(b => b.text().startsWith('Tasks'))!.trigger('click')
    await settle()
    expect(w.text()).toContain('No Tasks match “water”.')
    expect(w.text()).not.toContain('No records match')
  })

  it('keeps one live region in the page and announces the result count in it', async () => {
    const w = mountPalette()
    const region = () => w.findAll('[role="status"]')
    expect(region()).toHaveLength(1)
    await search(w, 'water')
    expect(region()).toHaveLength(1)
    expect(region()[0]!.text()).toBe('15 results')
  })

  it('shows a note\'s excerpt, highlighted', async () => {
    getMock.mockImplementation((url: string) => Promise.resolve(url === SEARCH_ROUTES.quick
      ? { groups: [{ entityType: 'Notes', count: 1, items: [hit({ entityType: 'Notes', entityId: 'n1', title: 'Site visit', excerpt: '…tested water quality…', statusDisplayName: null })] }], total: 1 }
      : { tag: [] }))
    const w = mountPalette()
    await search(w, 'water')
    const row = options(w)[0]!
    expect(row.text()).toContain('…tested water quality…')
    expect(row.findAll('mark').map(m => m.text())).toContain('water')
  })

  it('keeps the key hints out of the action\'s name and states its shortcut', async () => {
    const w = mountPalette()
    await search(w, 'water')
    const action = options(w).find(o => o.text().includes('in search page'))!
    expect(action.attributes('aria-keyshortcuts')).toBe('Shift+Enter')
    expect(action.find('kbd').element.closest('[aria-hidden="true"]')).not.toBeNull()
  })

  it('on a phone keeps every chip and its count after limiting, from the unlimited answer', async () => {
    screen.phone = true
    const w = mountPalette()
    await search(w, 'water')
    await w.findAll('button[aria-pressed]').find(b => b.text().startsWith('Projects'))!.trigger('click')
    await settle()
    const chips = w.findAll('button[aria-pressed]').map(b => b.text().replace(/\s+/g, ' '))
    expect(chips).toEqual(['All 15', 'Partners 12', 'Projects 3'])
    expect(w.findAll('button').find(b => b.text().includes('See all'))!.text()).toContain('See all 3 results')
  })
})
