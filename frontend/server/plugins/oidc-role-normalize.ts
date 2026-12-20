import { sessionHooks } from 'nuxt-oidc-auth/runtime/server/utils/session.js'
import type { KeycloakUser } from '~~/layers/identity/types'
import { rolesFromClaims } from '~~/layers/shared/utils/keycloak-roles'

interface TokenPayload {
  sub: string
  email?: string
  name?: string
  preferred_username?: string
  exp?: number
  roles?: unknown
  realm_access?: unknown
}

/**
 * Pure access-token-payload → KeycloakUser. Role priority: top-level `roles`
 * claim, then nested realm_access.roles, then []. Exported for unit testing.
 */
export function normalizeUser(payload: TokenPayload): KeycloakUser {
  return {
    sub: payload.sub,
    email: payload.email ?? null,
    name: payload.name ?? null,
    preferredUsername: payload.preferred_username ?? null,
    roles: rolesFromClaims(payload),
    expiresAt: payload.exp ?? null,
  }
}

type NitroPluginFactory = (plugin: () => Promise<void>) => unknown
const defineNitroPluginFn: NitroPluginFactory =
  (globalThis as unknown as { defineNitroPlugin?: NitroPluginFactory }).defineNitroPlugin ??
  ((p) => p)

interface SessionLike {
  accessToken?: string
  idToken?: string
  user?: unknown
}

export default defineNitroPluginFn(async () => {
  const applyNormalized = (session: SessionLike) => {
    const token = session.accessToken ?? session.idToken
    if (!token) return
    const payload = decodeJwtPayload(token)
    if (!payload) return
    session.user = normalizeUser(payload)
  }
  sessionHooks.hook('fetch', (session) => {
    applyNormalized(session as SessionLike)
  })
  sessionHooks.hook('refresh', (session) => {
    applyNormalized(session as SessionLike)
  })
})

/** Decode a JWT payload without verifying — the sealed cookie's AEAD tag is the integrity guarantee. */
export function decodeJwtPayload(jwt: string): TokenPayload | null {
  try {
    const parts = jwt.split('.')
    if (parts.length !== 3 || !parts[1]) return null
    const b64 = parts[1].replace(/-/g, '+').replace(/_/g, '/')
    const padded = b64 + '='.repeat((4 - (b64.length % 4)) % 4)
    // Server plugin → always Node: Buffer decodes UTF-8 correctly. atob() returns a
    // Latin-1 byte string and would corrupt multi-byte names (e.g. Turkish ç/ğ/ı/ö/ş/ü).
    const json = Buffer.from(padded, 'base64').toString('utf-8')
    return JSON.parse(json) as TokenPayload
  } catch {
    return null
  }
}
