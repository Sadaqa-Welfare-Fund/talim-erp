// @vitest-environment nuxt
/**
 * /search: reads its state from the URL, asks once, and searches again a
 * moment after the reader stops typing.
 */
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import type { Pinia } from 'pinia'

const postMock = vi.hoisted(() => vi.fn())
const getMock = vi.hoisted(() => vi.fn(() => Promise.resolve({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })))
const screen = vi.hoisted(() => ({ phone: false }))

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {}, handleAuthFailure: async () => {} }))
mockNuxtImport('useApi', () => () => ({ post: postMock, get: getMock }))
mockNuxtImport('navigateTo', () => vi.fn())
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true, id: { value: 'u1' } }))
mockNuxtImport('useMediaQuery', () => (q: string) => ref(q.includes('767') ? screen.phone : false))

import SearchPage from '../pages/search/index.vue'
import { useSearchStore } from '../stores/useSearchStore'

const ANSWER = {
  items: [{ entityType: 'Projects', entityId: 'j1', title: 'Water tanks', code: null, excerpt: null, status: null, statusDisplayName: null, parent: null, responsible: null, updatedOnUtc: '2026-11-30T10:00:00Z' }],
  page: 1, pageSize: 20, totalCount: 1, totalPages: 1,
  facets: { types: [{ key: 'Projects', count: 1 }], tags: [], countries: [], responsible: [] },
  ignoredTypes: [],
}

async function mountPage(query: Record<string, string>) {
  const qs = new URLSearchParams(query).toString()
  const w = await mountSuspended(SearchPage, { route: `/search${qs ? `?${qs}` : ''}` })
  await flushPromises()
  return w
}

beforeEach(() => {
  screen.phone = false
  postMock.mockReset().mockResolvedValue(ANSWER)
})

afterEach(() => {
  vi.useRealTimers()
  const s = useSearchStore(useNuxtApp().$pinia as Pinia)
  s.fromQuery({})
})

describe('/search', () => {
  it('reads the URL and asks once', async () => {
    const w = await mountPage({ q: 'water', types: 'Projects' })
    expect(postMock).toHaveBeenCalledTimes(1)
    expect(postMock.mock.calls[0]![1]).toMatchObject({ q: 'water', types: ['Projects'] })
    expect(w.find<HTMLInputElement>('#search-q').element.value).toBe('water')
    expect(w.text()).toContain('Water tanks')
  })

  it('searches again 300 ms after the last keystroke, from the first page', async () => {
    const w = await mountPage({ page: '3' })
    vi.useFakeTimers()
    postMock.mockClear()
    await w.find('#search-q').setValue('tanks')
    await vi.advanceTimersByTimeAsync(299)
    expect(postMock).not.toHaveBeenCalled()
    await vi.advanceTimersByTimeAsync(1)
    expect(postMock).toHaveBeenCalledTimes(1)
    expect(postMock.mock.calls[0]![1]).toMatchObject({ q: 'tanks', pageNumber: 1 })
  })

  it('searches at once on Enter', async () => {
    const w = await mountPage({})
    postMock.mockClear()
    const input = w.find('#search-q')
    await input.setValue('tanks')
    await input.trigger('keydown', { key: 'Enter' })
    await flushPromises()
    expect(postMock).toHaveBeenCalledTimes(1)
  })

  it('writes the state it asked for to the address bar', async () => {
    await mountPage({})
    const s = useSearchStore(useNuxtApp().$pinia as Pinia)
    s.q = 'tanks'
    await s.applyFilters()
    await vi.waitFor(() => expect(useRouter().currentRoute.value.query).toEqual({ q: 'tanks' }))
  })

  it('applies an edit of the filter tree from the first page', async () => {
    const w = await mountPage({ page: '2' })
    postMock.mockClear()
    const next = { match: 'all', conditions: [{ field: 'tag', operator: 'in', values: ['t1'] }] }
    w.findComponent({ name: 'SearchFilterTree' }).vm.$emit('update:filter', next)
    await flushPromises()
    expect(postMock).toHaveBeenCalledTimes(1)
    expect(postMock.mock.calls[0]![1]).toMatchObject({ filter: next, pageNumber: 1 })
  })

  it('caps the query at 200 characters', async () => {
    const w = await mountPage({})
    expect(w.find('#search-q').attributes('maxlength')).toBe('200')
  })
})

describe('/search on a phone', () => {
  beforeEach(() => { screen.phone = true })

  it('swaps the tree and the facets for the filters sheet, keeps the bar sticky and the rows compact', async () => {
    const w = await mountPage({ q: 'water' })
    expect(w.findComponent({ name: 'SearchFiltersSheet' }).exists()).toBe(true)
    expect(w.findComponent({ name: 'SearchFilterTree' }).exists()).toBe(false)
    expect(w.findComponent({ name: 'SearchFacets' }).exists()).toBe(false)
    expect(w.find('[data-testid="search-bar"]').classes()).toContain('sticky')
    expect(w.findComponent({ name: 'SearchResults' }).props('compact')).toBe(true)
  })

  it('on a desktop keeps the tree and the facets, without the sheet', async () => {
    screen.phone = false
    const w = await mountPage({ q: 'water' })
    expect(w.findComponent({ name: 'SearchFiltersSheet' }).exists()).toBe(false)
    expect(w.findComponent({ name: 'SearchFilterTree' }).exists()).toBe(true)
    expect(w.findComponent({ name: 'SearchFacets' }).exists()).toBe(true)
    expect(w.find('[data-testid="search-bar"]').classes()).not.toContain('sticky')
  })
})
