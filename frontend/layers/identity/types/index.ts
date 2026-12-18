/** Normalized identity from the Keycloak access token (set by the role-normalize plugin). */
export interface KeycloakUser {
  sub: string
  email: string | null
  name: string | null
  preferredUsername: string | null
  roles: string[]
  expiresAt: number | null
}

export type AuthFailureReason = 'login' | 'access-denied'

/**
 * GET /api/identity/me — the caller's identity plus their flattened authz.
 * `roles` are the assigned role keys; `permissions` is the FLAT list the UI gates
 * on. `id` is the LOCAL user id (null when the account is not yet mirrored);
 * `externalId` is the Keycloak subject.
 */
export interface MyAccessResponse {
  id: string | null
  externalId: string
  username: string
  email: string | null
  firstName: string | null
  lastName: string | null
  displayName: string
  isActive: boolean
  roles: string[]
  permissions: string[]
}
