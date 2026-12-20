import { describe, expect, it } from 'vitest'
import { decodeSearchFilter, encodeSearchFilter, searchPageLocation, tagFilter } from '../utils/search-url'
import type { SearchFilter } from '../types/search'

describe('encodeSearchFilter / decodeSearchFilter', () => {
  it('round-trips a filter, groups and booleans included', () => {
    const filter: SearchFilter = {
      match: 'all',
      conditions: [
        { field: 'tag', operator: 'in', values: ['t1', 't2'] },
        { group: { match: 'any', conditions: [{ field: 'isActive', operator: 'is', values: [true] }] } },
      ],
    }
    expect(decodeSearchFilter(encodeSearchFilter(filter))).toEqual(filter)
  })

  it.each([
    ['not json', '{nope'],
    ['a bare value', '"tag"'],
    ['an unknown match', '{"match":"some","conditions":[{"field":"tag","operator":"in","values":["a"]}]}'],
    ['no conditions', '{"match":"all","conditions":[]}'],
    ['a malformed condition', '{"match":"all","conditions":[{"field":"tag"}]}'],
  ])('reads %s as no filter', (_, raw) => {
    expect(decodeSearchFilter(raw)).toBeNull()
  })

  it('reads a missing or repeated param as no filter', () => {
    expect(decodeSearchFilter(undefined)).toBeNull()
    expect(decodeSearchFilter(null)).toBeNull()
    expect(decodeSearchFilter(['a', 'b'])).toBeNull()
  })
})

describe('tagFilter', () => {
  it('is one "tag in [id]" condition', () => {
    expect(tagFilter('t1')).toEqual({ match: 'all', conditions: [{ field: 'tag', operator: 'in', values: ['t1'] }] })
  })
})

describe('searchPageLocation', () => {
  it('omits everything unset', () => {
    expect(searchPageLocation({})).toEqual({ path: '/search', query: {} })
    expect(searchPageLocation({ q: '  ', types: [], filter: null })).toEqual({ path: '/search', query: {} })
  })

  it('carries the trimmed query, comma-joined types and the encoded filter', () => {
    const loc = searchPageLocation({ q: ' water ', types: ['Partners', 'Projects'], filter: tagFilter('t1') })
    expect(loc.query).toEqual({
      q: 'water',
      types: 'Partners,Projects',
      filter: encodeSearchFilter(tagFilter('t1')),
    })
  })
})
