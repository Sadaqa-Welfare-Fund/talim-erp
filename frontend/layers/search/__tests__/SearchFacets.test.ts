import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

const postMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ post: postMock }))

import SearchFacets from '../components/SearchFacets.vue'
import { useSearchStore } from '../stores/useSearchStore'
import type { SearchFacets as Facets, SearchResponse } from '../types/search'

const FACETS: Facets = {
  types: [{ key: 'Projects', count: 31 }],
  status: [{ key: 'InProgress', displayName: 'In Progress', count: 18 }, { key: 'Draft', displayName: 'Draft', count: 9 }],
  tags: [{ id: 't1', name: 'WASH', count: 22 }],
  countries: [{ id: 'c1', name: 'Kenya', count: 17 }],
  responsible: [{ id: 'u1', name: 'Amina Yusuf', count: 11 }],
}

function answer(facets: Facets = FACETS): SearchResponse {
  return { items: [], page: 1, pageSize: 20, totalCount: 31, totalPages: 2, facets, ignoredTypes: [] }
}

async function mountFacets(setup?: (s: ReturnType<typeof useSearchStore>) => void, facets: Facets = FACETS) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const store = useSearchStore()
  setup?.(store)
  postMock.mockResolvedValue(answer(facets))
  await store.fetch()
  const w = mount(SearchFacets, { global: { plugins: [pinia] } })
  return { w, store }
}

const box = (w: Awaited<ReturnType<typeof mountFacets>>['w'], label: string) =>
  w.findAll('label').find(l => l.text().includes(label))!.find<HTMLInputElement>('input[type="checkbox"]')

beforeEach(() => postMock.mockReset())

describe('SearchFacets', () => {
  it('lists each facet with its buckets and counts', async () => {
    const { w } = await mountFacets(s => { s.types = ['Projects'] })
    const groups = w.findAll('[role="group"]').map(g => g.attributes('aria-label'))
    expect(groups).toEqual(['Status', 'Tag', 'Country', 'Responsible'])
    expect(w.text()).toContain('WASH')
    expect(w.text()).toContain('22')
  })

  it.each([
    ['WASH', { field: 'tag', operator: 'in', values: ['t1'] }],
    ['Kenya', { field: 'country', operator: 'in', values: ['c1'] }],
    ['Amina Yusuf', { field: 'responsible', operator: 'in', values: ['u1'] }],
    ['In Progress', { field: 'status', operator: 'in', values: ['Projects:InProgress'] }],
  ])('ticking %s adds the matching condition to the filter', async (label, condition) => {
    const { w, store } = await mountFacets(s => { s.types = ['Projects'] })
    await box(w, label).setValue(true)
    await flushPromises()
    expect(store.filter).toEqual({ match: 'all', conditions: [condition] })
    expect(postMock.mock.calls.at(-1)![1]).toMatchObject({ filter: { match: 'all', conditions: [condition] }, pageNumber: 1 })
    expect(box(w, label).element.checked).toBe(true)
  })

  it('unticking takes the value out again', async () => {
    const { w, store } = await mountFacets(s => { s.filter = { match: 'all', conditions: [{ field: 'tag', operator: 'in', values: ['t1'] }] } })
    expect(box(w, 'WASH').element.checked).toBe(true)
    await box(w, 'WASH').setValue(false)
    await flushPromises()
    expect(store.filter).toBeNull()
  })

  it('hides the status facet when the answer has none', async () => {
    const { w } = await mountFacets(undefined, { ...FACETS, status: undefined })
    expect(w.findAll('[role="group"]').map(g => g.attributes('aria-label'))).not.toContain('Status')
  })

  it('disables a bucket the filter cannot take', async () => {
    const nested = { match: 'any' as const, conditions: [{ group: { match: 'all' as const, conditions: [{ field: 'tag', operator: 'in', values: ['t9'] }] } }] }
    const { w } = await mountFacets(s => { s.filter = nested })
    expect(box(w, 'Kenya').attributes('disabled')).toBeDefined()
  })
})
