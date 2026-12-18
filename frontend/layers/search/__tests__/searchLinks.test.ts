import { describe, expect, it } from 'vitest'
import { searchHitLink } from '../utils/search-links'
import type { SearchHit } from '../types/search'

function hit(overrides: Partial<SearchHit> = {}): SearchHit {
  return {
    entityType: 'Partners',
    entityId: 'abc',
    title: 'T',
    code: null,
    excerpt: null,
    status: null,
    statusDisplayName: null,
    parent: null,
    responsible: null,
    updatedOnUtc: '2026-11-30T10:12:00+00:00',
    ...overrides,
  }
}

describe('searchHitLink', () => {
  it.each([
    ['Partners', '/partners/abc'],
    ['Contacts', '/contacts/abc'],
    ['Campaigns', '/campaigns/abc'],
    ['Projects', '/projects/abc'],
  ] as const)('%s opens its detail page', (entityType, to) => {
    expect(searchHitLink(hit({ entityType }))).toBe(to)
  })

  it('a task opens on the tasks screen, selected', () => {
    expect(searchHitLink(hit({ entityType: 'Tasks', entityId: 'a b' }))).toBe('/tasks?task=a%20b')
  })

  it('a note with a partner parent links to the partner', () => {
    const parent = { entityType: 'Partners', entityId: 'p1', name: 'P' } as const
    expect(searchHitLink(hit({ entityType: 'Notes', parent }))).toBe('/partners/p1')
  })

  it('a document whose parent is a task links to the selected task', () => {
    const parent = { entityType: 'Tasks', entityId: 't1', name: null } as const
    expect(searchHitLink(hit({ entityType: 'Documents', parent }))).toBe('/tasks?task=t1')
  })

  it('a note or document without a parent falls back to its list', () => {
    expect(searchHitLink(hit({ entityType: 'Notes' }))).toBe('/notes')
    expect(searchHitLink(hit({ entityType: 'Documents' }))).toBe('/documents')
  })

  it('an unknown own type falls back to the search page', () => {
    expect(searchHitLink(hit({ entityType: 'Widgets' as SearchHit['entityType'] }))).toBe('/search')
  })

  it('a note whose parent is an unknown type falls back to the list', () => {
    const parent = { entityType: 'Widgets', entityId: 'w', name: null } as unknown as SearchHit['parent']
    expect(searchHitLink(hit({ entityType: 'Notes', parent }))).toBe('/notes')
  })
})
