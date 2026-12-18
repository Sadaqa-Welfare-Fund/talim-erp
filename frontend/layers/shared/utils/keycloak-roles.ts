/**
 * Keycloak role priority, shared by the server session-normalizer and the client
 * `useAuth` fallback so the two never disagree: top-level `roles` claim →
 * `realm_access.roles` → []. Pure + framework-free (importable from server + client).
 */
export function rolesFromClaims(
  claims: { roles?: unknown; realm_access?: unknown } | null | undefined,
): string[] {
  if (!claims) return []
  if (Array.isArray(claims.roles)) return claims.roles as string[]
  const realm = claims.realm_access
  if (realm && typeof realm === 'object' && Array.isArray((realm as { roles?: unknown }).roles)) {
    return (realm as { roles: string[] }).roles
  }
  return []
}
