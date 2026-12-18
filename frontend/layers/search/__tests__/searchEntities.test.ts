import { describe, expect, it } from 'vitest'
import { SEARCH_ENTITY_TYPES } from '../types/search'
import { SEARCH_ENTITY_META, searchEntityMeta } from '../constants/search-entities'
import { SEARCH_ROUTES } from '../constants/search-routes'

describe('SEARCH_ENTITY_META', () => {
  it('covers all seven types with every field filled', () => {
    expect(SEARCH_ENTITY_TYPES).toHaveLength(7)
    for (const type of SEARCH_ENTITY_TYPES) {
      const m = SEARCH_ENTITY_META[type]
      expect(m.label).toBeTruthy()
      expect(m.plural).toBeTruthy()
      expect(m.icon).toMatch(/^i-lucide-/)
      expect(m.colour).toBeTruthy()
      expect(m.dot).toBeTruthy()
      expect(m.ink).toBeTruthy()
      expect(m.resource).toBeTruthy()
    }
  })

  it('gates on the matching srm resource', () => {
    expect(SEARCH_ENTITY_META.Partners.resource).toBe('partners')
    expect(SEARCH_ENTITY_META.Documents.resource).toBe('documents')
  })

  it('falls back to a neutral meta for an unknown type', () => {
    const m = searchEntityMeta('Widgets')
    expect(m.resource).toBeNull()
    expect(m.label).toBe('Widgets')
  })
})

describe('SEARCH_ROUTES', () => {
  it('names the three endpoints', () => {
    expect(SEARCH_ROUTES).toEqual({
      quick: '/api/srm/search/quick',
      search: '/api/srm/search',
      fields: '/api/srm/search/fields',
    })
  })
})
