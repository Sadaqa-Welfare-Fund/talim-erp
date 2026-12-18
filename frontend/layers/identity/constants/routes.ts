/**
 * Identity endpoints — mirrors the backend `/api/identity/*` authz surface.
 * Never concatenate paths at call sites — reference these.
 *
 * ID CONVENTION: role/history operations use the LOCAL user id; the single-user
 * fetch uses the Keycloak `externalId`. See `useIdentityAdmin`.
 */
const BASE = '/api/identity' as const

export const IdentityRoutes = {
  /** The caller's identity + flat grants. 200 even for unprovisioned (permissions: []). */
  me: `${BASE}/me`,

  // ── Directory ──────────────────────────────────────────────────────────────
  /**
   * Paged user directory. Takes `page` / `pageSize` (note `page`, not the
   * `pageNumber` the SRM lists use), plus `search`, `role` and
   * `includeInactive` — all three are supported and all three are sent.
   */
  users: `${BASE}/users`,
  /** One directory user, by Keycloak external id. */
  userByExternalId: (externalId: string) => `${BASE}/users/${externalId}`,
  /** Trigger the async directory sync job (204). */
  syncUsers: `${BASE}/users/sync`,

  // ── User ↔ roles (keyed by LOCAL id) ─────────────────────────────────────────
  userRoles: (id: string) => `${BASE}/users/${id}/roles`,
  revokeUserRole: (id: string, roleId: string) => `${BASE}/users/${id}/roles/${roleId}`,
  userRoleHistory: (id: string) => `${BASE}/users/${id}/roles/history`,
  // Lifecycle: LOCAL id. `userById` is the DELETE target; the GET of the same
  // shape above (`userByExternalId`) takes the Keycloak externalId.
  deactivateUser: (id: string) => `${BASE}/users/${id}/deactivate`,
  reactivateUser: (id: string) => `${BASE}/users/${id}/reactivate`,
  userById: (id: string) => `${BASE}/users/${id}`,

  // ── Catalog — roles ──────────────────────────────────────────────────────────
  roles: `${BASE}/authz/roles`,
  roleByKey: (key: string) => `${BASE}/authz/roles/${key}`,
  rolePermissions: (key: string) => `${BASE}/authz/roles/${key}/permissions`,

  // ── Catalog — permissions ───────────────────────────────────────────────────
  // Read-only AS USED HERE, not as offered: the API also exposes POST, PUT
  // (description only) and DELETE, refusing only `isSystem` rows. Not wiring
  // them is a scope decision.
  permissions: `${BASE}/authz/permissions`,
} as const
