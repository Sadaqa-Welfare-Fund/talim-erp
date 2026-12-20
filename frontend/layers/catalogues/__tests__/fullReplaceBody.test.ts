import { describe, expect, it } from 'vitest'

import { fullReplaceBody } from '~~/layers/catalogues/utils/full-replace-body'
import type { CatalogueRow } from '~~/layers/catalogues/types/catalogue-admin'

function row(overrides: Partial<CatalogueRow> = {}): CatalogueRow {
  return {
    id: 'r1',
    name: 'Education',
    isActive: true,
    createdOnUtc: '2026-01-01T00:00:00Z',
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    ...overrides,
  }
}

describe('fullReplaceBody', () => {
  it('sends the name and the flag for a name-only row', () => {
    expect(fullReplaceBody(row({ isActive: false }), true)).toEqual({ name: 'Education', isActive: true })
  })

  it('carries the description back unchanged, so a retire cannot clear it', () => {
    expect(fullReplaceBody(row({ description: 'Schools' }), false))
      .toEqual({ name: 'Education', description: 'Schools', isActive: false })
  })

  it('carries a null description as null rather than dropping it', () => {
    expect(fullReplaceBody(row({ description: null }), false))
      .toEqual({ name: 'Education', description: null, isActive: false })
  })

  it('carries the code back unchanged', () => {
    expect(fullReplaceBody(row({ name: 'Sudan', code: 'SDN' }), false))
      .toEqual({ name: 'Sudan', code: 'SDN', isActive: false })
  })

  it('never sends the audit stamps or the id', () => {
    const body = fullReplaceBody(row({ lastModifiedBy: 'u1' }), true)
    expect(Object.keys(body).sort()).toEqual(['isActive', 'name'])
  })
})
