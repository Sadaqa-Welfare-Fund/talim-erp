import { describe, expect, it } from 'vitest'
import {
  closePermissions,
  dependentsOf,
  missingImplications,
} from '~~/layers/identity/constants/permission-implications'

/** The shape of the real catalogue: SRM has a gate, authz does not. */
const CATALOG = [
  'srm.access',
  'srm:partners.read',
  'srm:partners.manage',
  'srm:contacts.read',
  'srm:contacts.manage',
  'authz.read',
  'authz.manage',
]

const sorted = (keys: string[]) => [...keys].sort()

describe('closePermissions', () => {
  it('adds the read that manage depends on', () => {
    // The backend grants nothing hierarchically, so manage alone is a role that
    // the nav offers and the first request refuses.
    expect(sorted(closePermissions(['srm:partners.manage'], CATALOG)))
      .toEqual(['srm.access', 'srm:partners.manage', 'srm:partners.read'])
  })

  it('handles a module-level pair, which spells the row the same way', () => {
    expect(sorted(closePermissions(['authz.manage'], CATALOG)))
      .toEqual(['authz.manage', 'authz.read'])
  })

  it('adds the module gate to any permission of a gated module', () => {
    expect(closePermissions(['srm:contacts.read'], CATALOG)).toContain('srm.access')
  })

  it('adds no gate to a module that publishes none', () => {
    // THE ASSERTION THAT PROVES THE RULE IS MODEL-DRIVEN rather than shaped
    // around `srm`. `authz` has no `.access` key, so it falls out untouched
    // without being named anywhere.
    expect(sorted(closePermissions(['authz.read'], CATALOG))).toEqual(['authz.read'])
  })

  it('never adds a key the catalogue does not contain', () => {
    // A derived key that does not exist would be sent to an endpoint that
    // rejects the whole payload.
    const thin = ['srm:notes.manage']
    expect(closePermissions(['srm:notes.manage'], thin)).toEqual(['srm:notes.manage'])
  })

  it('drops a selected key the catalogue does not contain', () => {
    expect(closePermissions(['srm:ghost.read'], CATALOG)).toEqual([])
  })

  it('is idempotent', () => {
    const once = closePermissions(['srm:partners.manage'], CATALOG)
    expect(sorted(closePermissions(once, CATALOG))).toEqual(sorted(once))
  })

  it('leaves a gate on its own alone', () => {
    // `srm.access` is not a row, so it has no read sibling to imply.
    expect(closePermissions(['srm.access'], CATALOG)).toEqual(['srm.access'])
  })
})

describe('dependentsOf', () => {
  it('takes manage with read', () => {
    // "This role must not read partners" cannot coexist with "it may manage
    // them".
    expect(dependentsOf('srm:partners.read', CATALOG)).toEqual(['srm:partners.manage'])
  })

  it('takes the whole module with its gate', () => {
    expect(sorted(dependentsOf('srm.access', CATALOG))).toEqual([
      'srm:contacts.manage',
      'srm:contacts.read',
      'srm:partners.manage',
      'srm:partners.read',
    ])
  })

  it('leaves other modules alone when a gate goes', () => {
    expect(dependentsOf('srm.access', CATALOG)).not.toContain('authz.read')
  })

  it('takes nothing with a manage', () => {
    expect(dependentsOf('srm:partners.manage', CATALOG)).toEqual([])
  })
})

describe('missingImplications', () => {
  it('names what an illegal set is missing', () => {
    expect(sorted(missingImplications(['srm:partners.manage'], CATALOG)))
      .toEqual(['srm.access', 'srm:partners.read'])
  })

  it('is empty for a legal set', () => {
    const legal = closePermissions(['srm:partners.manage'], CATALOG)
    expect(missingImplications(legal, CATALOG)).toEqual([])
  })
})
