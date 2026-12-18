import { describe, expect, it } from 'vitest'
import type { RoleHistoryEntry } from '~~/layers/identity/types/access'

/**
 * The badge's tint, extracted from the page's own expression so the rule can be
 * asserted without mounting a route component that loads a directory, a role
 * list and a history in three requests.
 *
 * It mirrors `team-management/[externalId]/index.vue`. That is the weakness of
 * this test and it is worth naming: it proves the RULE, not the wiring. What it
 * does catch is the defect that shipped — the comparison and the wire
 * disagreeing on case — because the fixture below is the wire's spelling.
 */
function tint(entry: RoleHistoryEntry): 'granted' | 'revoked' {
  return entry.action === 'assigned' ? 'granted' : 'revoked'
}

function entry(action: RoleHistoryEntry['action']): RoleHistoryEntry {
  return {
    roleKey: 'srm-admin',
    action,
    actorUserId: 'c0f82899-2915-4877-b2fa-4fa41f8162e8',
    occurredUtc: '2026-08-05T21:44:14Z',
  }
}

describe('role history badge', () => {
  it('tints a grant as a grant', () => {
    // THE DEFECT THIS EXISTS FOR. The type declared `'Assigned' | 'Revoked'`
    // while the API sends `"assigned"`, so the comparison was never true and
    // every grant rendered in the revoked tint. Nothing warned: the badge is
    // CSS-uppercased, so the label looked right and only the colour was wrong,
    // and a union naming both cases looks exhaustive to reader and compiler
    // alike.
    expect(tint(entry('assigned'))).toBe('granted')
  })

  it('tints a revocation as a revocation', () => {
    expect(tint(entry('revoked'))).toBe('revoked')
  })

  it('accepts only the wire spelling', () => {
    // A capitalised literal must not typecheck. If this line ever compiles, the
    // union has drifted back and the grant branch is unreachable again.
    // @ts-expect-error the API sends lowercase
    const wrong: RoleHistoryEntry['action'] = 'Assigned'
    expect(wrong).toBeDefined()
  })
})
