import { describe, expect, it } from 'vitest'
import { hasRole, hasAnyRole, hasPermission } from '~~/layers/shared/utils/permission-checks'

// The authorization model is a FLAT permission list from GET /api/identity/me.
// There is no module grouping and no super-admin wildcard — `platform-admin`
// simply carries every permission — so there is nothing here to short-circuit.
const permissions = ['srm:partners.read', 'srm:partners.manage', 'srm:projects.read', 'authz.read']

describe('hasRole / hasAnyRole (Keycloak realm roles)', () => {
  it('hasRole matches exactly', () => {
    expect(hasRole(['Admin', 'PM'], 'Admin')).toBe(true)
    expect(hasRole(['Admin'], 'admin')).toBe(false)
    expect(hasRole([], 'Admin')).toBe(false)
  })
  it('hasAnyRole matches when any name is present', () => {
    expect(hasAnyRole(['PM'], 'Admin', 'PM')).toBe(true)
    expect(hasAnyRole(['Viewer'], 'Admin', 'PM')).toBe(false)
    expect(hasAnyRole(['Admin'])).toBe(false)
  })
})

describe('hasPermission', () => {
  it('matches a permission in the list', () => {
    expect(hasPermission(permissions, 'srm:partners.manage')).toBe(true)
    expect(hasPermission(permissions, 'srm:projects.read')).toBe(true)
  })

  it('is case-insensitive', () => {
    expect(hasPermission(permissions, 'SRM:PARTNERS.MANAGE')).toBe(true)
    expect(hasPermission(['SRM:Partners.Read'], 'srm:partners.read')).toBe(true)
  })

  it('returns false for an ungranted permission', () => {
    expect(hasPermission(permissions, 'srm:projects.manage')).toBe(false)
  })

  it('returns false for null/undefined/empty grants', () => {
    expect(hasPermission(null, 'srm:partners.read')).toBe(false)
    expect(hasPermission(undefined, 'srm:partners.read')).toBe(false)
    expect(hasPermission([], 'srm:partners.read')).toBe(false)
  })

  it('does NOT normalize separators — the colon is load-bearing', () => {
    // The grammar is `<module>[:<resource>].<action>`: the colon introduces a
    // RESOURCE segment, so module-level keys take a bare dot. Matching is exact
    // apart from case, and this is deliberate — a lenient matcher would let a
    // malformed key silently gate something. `authz:read` once shipped in place
    // of `authz.read` and disabled UserPicker for every user.
    expect(hasPermission(['authz.read'], 'authz:read')).toBe(false)
    expect(hasPermission(['srm:partners.read'], 'srm.partners.read')).toBe(false)
    expect(hasPermission(['authz.read'], 'authz.read')).toBe(true)
  })

  it('has no wildcard — every key must be present explicitly', () => {
    expect(hasPermission(permissions, 'anything.at.all')).toBe(false)
  })
})
