import { describe, expect, it, vi } from 'vitest'

vi.mock('nuxt-oidc-auth/runtime/server/utils/session.js', () => ({
  sessionHooks: { hook: vi.fn() },
}))

import { normalizeUser, decodeJwtPayload } from '~~/server/plugins/oidc-role-normalize'

interface TokenPayload {
  sub: string
  email?: string
  name?: string
  preferred_username?: string
  exp?: number
  roles?: string[]
  realm_access?: { roles?: string[] }
}
function payload(extra: Partial<TokenPayload>): TokenPayload {
  return { sub: 'user-123', email: 'jane@talim.app', ...extra }
}

describe('normalizeUser', () => {
  it('uses top-level roles claim when present', () => {
    expect(normalizeUser(payload({ roles: ['Admin', 'PM'] })).roles).toEqual(['Admin', 'PM'])
  })
  it('falls back to realm_access.roles', () => {
    expect(normalizeUser(payload({ realm_access: { roles: ['Viewer'] } })).roles).toEqual([
      'Viewer',
    ])
  })
  it('prefers top-level roles over realm_access', () => {
    expect(
      normalizeUser(payload({ roles: ['Admin'], realm_access: { roles: ['X'] } })).roles,
    ).toEqual(['Admin'])
  })
  it('returns empty roles when neither claim present', () => {
    expect(normalizeUser(payload({})).roles).toEqual([])
  })
  it('returns empty roles for malformed (non-array) claims', () => {
    // @ts-expect-error testing defensive handling
    expect(normalizeUser(payload({ roles: 'nope', realm_access: 'nope' })).roles).toEqual([])
  })
  it('maps identity fields onto the normalized shape', () => {
    expect(
      normalizeUser(
        payload({ sub: 'abc', email: 'a@b.c', name: 'A B', preferred_username: 'a.b', exp: 123 }),
      ),
    ).toEqual({
      sub: 'abc',
      email: 'a@b.c',
      name: 'A B',
      preferredUsername: 'a.b',
      roles: [],
      expiresAt: 123,
    })
  })
})

describe('decodeJwtPayload (UTF-8)', () => {
  function jwt(payload: Record<string, unknown>): string {
    return `header.${Buffer.from(JSON.stringify(payload)).toString('base64url')}.sig`
  }
  it('decodes multi-byte UTF-8 names without corruption (Turkish)', () => {
    expect(decodeJwtPayload(jwt({ sub: 'u1', name: 'Çağrı Gümüş' }))?.name).toBe('Çağrı Gümüş')
  })
  it('returns null for a malformed token', () => {
    expect(decodeJwtPayload('not-a-jwt')).toBeNull()
  })
})
