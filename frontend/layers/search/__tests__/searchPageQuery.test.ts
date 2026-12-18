import { describe, expect, it } from 'vitest'
import { parseSearchPageQuery, searchPageLocation } from '../utils/search-url'
import type { SearchFilter } from '../types/search'

const FILTER: SearchFilter = {
  match: 'all',
  conditions: [
    { field: 'status', operator: 'in', values: ['Projects:InProgress'] },
    { group: { match: 'any', conditions: [{ field: 'country', operator: 'in', values: ['c1'] }, { field: 'responsible', operator: 'in', values: ['me'] }] } },
  ],
}

describe('searchPageLocation with sort and page', () => {
  it('writes sort when set and page only past the first', () => {
    expect(searchPageLocation({ q: 'water', sort: 'updated', page: 3 }).query).toEqual({ q: 'water', sort: 'updated', page: '3' })
    expect(searchPageLocation({ q: 'water', page: 1 }).query).toEqual({ q: 'water' })
  })
})

describe('parseSearchPageQuery', () => {
  it('round-trips every part of the state, the filter included', () => {
    const state = { q: 'clean water', types: ['Partners', 'Projects'] as const, sort: 'updated' as const, page: 4, filter: FILTER }
    const back = parseSearchPageQuery(searchPageLocation({ ...state, types: [...state.types] }).query)
    expect(back).toEqual({ q: 'clean water', types: ['Partners', 'Projects'], sort: 'updated', page: 4, filter: FILTER })
  })

  it('reads an empty query as the defaults', () => {
    expect(parseSearchPageQuery({})).toEqual({ q: '', types: [], sort: null, page: 1, filter: null })
  })

  it('drops unknown or repeated types, a bad sort, a bad page and a bad filter', () => {
    expect(parseSearchPageQuery({ types: 'Partners,Widgets,Partners', sort: 'name', page: '-2', filter: '{nope' }))
      .toEqual({ q: '', types: ['Partners'], sort: null, page: 1, filter: null })
    expect(parseSearchPageQuery({ q: ['a', 'b'], page: '2.5' })).toEqual({ q: '', types: [], sort: null, page: 1, filter: null })
  })
})
