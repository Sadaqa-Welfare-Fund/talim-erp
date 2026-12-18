/**
 * Single source of truth for authorization checks. Pure + framework-free so
 * middleware, useAuth, useMyAccess, and page guards all agree. Two families:
 *   - Keycloak realm roles (from the access token): hasRole / hasAnyRole
 *   - In-app permissions (the flat `permissions[]` from GET /api/identity/me):
 *     hasPermission
 *
 * The backend flattens a user's roles into a single permission list; the UI gates
 * purely on membership in that list (no module grouping, no super-admin wildcard —
 * the `platform-admin` role simply carries every permission). The .NET backend is
 * the real enforcer; this only gates UI.
 */

export function hasRole(roles: readonly string[], name: string): boolean {
  return roles.includes(name)
}

export function hasAnyRole(roles: readonly string[], ...names: string[]): boolean {
  if (names.length === 0) return false
  return names.some((name) => roles.includes(name))
}

/** Case-insensitive membership over the caller's flat permission list. */
export function hasPermission(
  permissions: readonly string[] | null | undefined,
  permission: string,
): boolean {
  if (!permissions) return false
  const lower = permission.toLowerCase()
  return permissions.some((p) => p.toLowerCase() === lower)
}
