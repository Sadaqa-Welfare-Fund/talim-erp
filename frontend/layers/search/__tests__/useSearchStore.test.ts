import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const postMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ post: postMock }))

import { useSearchStore } from '../stores/useSearchStore'
import { SEARCH_ROUTES } from '../constants/search-routes'
import type { SearchResponse } from '../types/search'

function page(overrides: Partial<SearchResponse> = {}): SearchResponse {
  return {
    items: [],
    page: 1,
    pageSize: 20,
    totalCount: 0,
    totalPages: 0,
    facets: { types: [], tags: [], countries: [], responsible: [] },
    ignoredTypes: [],
    ...overrides,
  }
}

function deferred<T>() {
  let resolve!: (v: T) => void
  const promise = new Promise<T>((r) => { resolve = r })
  return { promise, resolve }
}

const lastBody = () => postMock.mock.calls.at(-1)![1]

beforeEach(() => {
  setActivePinia(createPinia())
  postMock.mockReset()
  postMock.mockResolvedValue(page())
})

describe('useSearchStore — request', () => {
  it('sends only the page when nothing is set (browse mode)', async () => {
    const s = useSearchStore()
    await s.fetch()
    expect(postMock).toHaveBeenCalledWith(SEARCH_ROUTES.search, { pageNumber: 1, pageSize: 20 })
  })

  it('sends the trimmed query, the types, the sort and the filter when set', async () => {
    const s = useSearchStore()
    s.q = '  water '
    s.types = ['Projects', 'Partners']
    s.sort = 'updated'
    s.filter = { match: 'all', conditions: [{ field: 'tag', operator: 'in', values: ['t1'] }] }
    await s.fetch()
    expect(lastBody()).toEqual({
      q: 'water',
      types: ['Projects', 'Partners'],
      sort: 'updated',
      pageNumber: 1,
      pageSize: 20,
      filter: { match: 'all', conditions: [{ field: 'tag', operator: 'in', values: ['t1'] }] },
    })
  })

  it('falls back from relevance to updated without a query, and omits the default sort', async () => {
    const s = useSearchStore()
    s.sort = 'relevance'
    expect(s.effectiveSort).toBe('updated')
    expect(s.canSortByRelevance).toBe(false)
    await s.fetch()
    expect(lastBody()).not.toHaveProperty('sort')

    s.q = 'water'
    expect(s.effectiveSort).toBe('relevance')
    s.sort = null
    expect(s.effectiveSort).toBe('relevance')
  })

  it('keeps the answer: rows, totals, facets and ignored types', async () => {
    postMock.mockResolvedValue(page({ totalCount: 31, totalPages: 2, ignoredTypes: ['Notes'], facets: { types: [{ key: 'Projects', count: 31 }], tags: [], countries: [], responsible: [] } }))
    const s = useSearchStore()
    await s.fetch()
    expect(s.totalCount).toBe(31)
    expect(s.totalPages).toBe(2)
    expect(s.ignoredTypes).toEqual(['Notes'])
    expect(s.facets?.types).toEqual([{ key: 'Projects', count: 31 }])
    expect(s.answered).toBe(true)
  })

  it('marks a failed read and keeps the rows on screen', async () => {
    const s = useSearchStore()
    postMock.mockResolvedValueOnce(page({ items: [{ entityType: 'Partners', entityId: 'p1', title: 'A', code: null, excerpt: null, status: null, statusDisplayName: null, parent: null, responsible: null, updatedOnUtc: '2026-11-30T10:00:00Z' }], totalCount: 1, totalPages: 1 }))
    await s.fetch()
    postMock.mockRejectedValueOnce(new Error('boom'))
    await s.fetch()
    expect(s.failed).toBe(true)
    expect(s.items).toHaveLength(1)
    expect(s.loading).toBe(false)
  })

  it('drops an answer that a newer request overtook', async () => {
    const first = deferred<SearchResponse>()
    const second = deferred<SearchResponse>()
    postMock.mockReturnValueOnce(first.promise).mockReturnValueOnce(second.promise)
    const s = useSearchStore()
    const a = s.fetch()
    const b = s.fetch()
    second.resolve(page({ totalCount: 9 }))
    await b
    first.resolve(page({ totalCount: 1 }))
    await a
    expect(s.totalCount).toBe(9)
  })
})

describe('useSearchStore — actions', () => {
  it('applyFilters goes back to the first page', async () => {
    const s = useSearchStore()
    s.pageNumber = 3
    await s.applyFilters()
    expect(lastBody().pageNumber).toBe(1)
  })

  it('setPage keeps the filters and asks for that page and size', async () => {
    const s = useSearchStore()
    s.q = 'water'
    await s.setPage({ pageNumber: 2, pageSize: 50 })
    expect(lastBody()).toEqual({ q: 'water', pageNumber: 2, pageSize: 50 })
  })

  it('setTypes and setSort refetch from the first page', async () => {
    const s = useSearchStore()
    s.pageNumber = 2
    await s.setTypes(['Notes'])
    expect(lastBody()).toEqual({ types: ['Notes'], pageNumber: 1, pageSize: 20 })
    s.q = 'water'
    await s.setSort('updated')
    expect(lastBody().sort).toBe('updated')
  })

  it('a facet tick adds the matching condition, and a second tick removes it', async () => {
    const s = useSearchStore()
    await s.toggleFacet('tag', 't1')
    expect(lastBody().filter).toEqual({ match: 'all', conditions: [{ field: 'tag', operator: 'in', values: ['t1'] }] })
    expect(s.isFacetOn('tag', 't1')).toBe(true)
    await s.toggleFacet('tag', 't1')
    expect(lastBody()).not.toHaveProperty('filter')
    expect(s.filter).toBeNull()
  })

  it('caps the pager at the backend search depth of 1000 rows', async () => {
    postMock.mockResolvedValue(page({ totalCount: 5000, totalPages: 250 }))
    const s = useSearchStore()
    await s.fetch()
    expect(s.pageableCount).toBe(1000)
  })
})

describe('useSearchStore — URL', () => {
  it('writes its state as the /search query and reads it back', () => {
    const s = useSearchStore()
    s.q = 'water'
    s.types = ['Projects']
    s.sort = 'updated'
    s.pageNumber = 2
    s.filter = { match: 'any', conditions: [{ field: 'responsible', operator: 'in', values: ['me'] }] }
    const query = s.toQuery()
    expect(query).toEqual({
      q: 'water',
      types: 'Projects',
      sort: 'updated',
      page: '2',
      filter: '{"match":"any","conditions":[{"field":"responsible","operator":"in","values":["me"]}]}',
    })

    const t = useSearchStore()
    t.fromQuery({})
    expect(t.q).toBe('')
    t.fromQuery(query)
    expect(t.toQuery()).toEqual(query)
  })

  it('records the query of each request it sends, for the address bar', async () => {
    const s = useSearchStore()
    expect(s.requestedQuery).toBeNull()
    s.q = 'water'
    await s.setPage({ pageNumber: 2, pageSize: 20 })
    expect(s.requestedQuery).toEqual({ q: 'water', page: '2' })
  })
})
