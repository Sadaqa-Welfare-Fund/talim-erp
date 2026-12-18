import type { ApiRequestOptions } from '~~/layers/shared/composables/useApi'
import { IdentityRoutes } from '../constants/routes'
import type { DirectoryUser, UsersPage, Role, RoleHistoryEntry, Permission } from '../types/access'

/** The minimal set of assign/revoke calls to move from `current` to `desired`. */
export interface RoleChangeSet {
  /** Role keys to assign (POST). */
  assign: string[]
  /** Role keys to revoke (mapped to roleId at the call site). */
  revoke: string[]
}

/** Pure: diff the desired role-key selection against the current one. */
export function computeRoleChanges(current: string[], desired: string[]): RoleChangeSet {
  const cur = new Set(current)
  const des = new Set(desired)
  return {
    assign: [...des].filter((k) => !cur.has(k)),
    revoke: [...cur].filter((k) => !des.has(k)),
  }
}

/**
 * The member page answers lifecycle failures itself: a 409 is a guard refusal
 * whose `detail` says which guard, not "Already recorded"; a 403 (lost
 * `authz.manage`) must not navigate an admin who can still READ the page to
 * /no-access.
 */
const LIFECYCLE_WRITE: ApiRequestOptions = { forbidden: 'soft', silent: true }

/**
 * Team-management admin calls (Phase 1: users + role assignment + history + sync).
 * Role catalog is read-only here (list for the editor); catalog mutation is
 * Phase 2. The role catalog is cached in `useState` — it changes rarely and every
 * editor needs it.
 */
export function useIdentityAdmin() {
  const api = useApi()
  const roleCatalog = useState<Role[] | null>('identity-role-catalog', () => null)
  const permissionCatalog = useState<Permission[] | null>('identity-permission-catalog', () => null)

  /**
   * Paged directory with optional filters (empties are dropped).
   *
   * `opts` exists so an embedded caller can soften the 403: Team management loads
   * this as its PAGE data and should still redirect on a forbidden response, while
   * `UserPicker` loads it from inside someone else's form, where a redirect would
   * destroy their draft. Default (omitted) keeps the redirect behaviour.
   */
  function listUsers(
    params: {
      page?: number
      pageSize?: number
      search?: string
      role?: string
      includeInactive?: boolean
    } = {},
    opts?: ApiRequestOptions,
  ) {
    const { page = 1, pageSize = 20, search, role, includeInactive } = params
    return api.get<UsersPage>(
      IdentityRoutes.users,
      {
        page,
        pageSize,
        ...(search?.trim() ? { search: search.trim() } : {}),
        ...(role ? { role } : {}),
        ...(includeInactive ? { includeInactive: true } : {}),
      },
      opts,
    )
  }
  /**
   * Provision a user in the IdP + the local store, without waiting for their
   * first login to sync them in. POSTs to the same `users` path (the verb
   * distinguishes it). The response maps 1:1 onto `DirectoryUser` and always
   * carries `roles: []` — a created user holds no access until roles are assigned.
   * Creates no password and sends no invitation email; sign-in is through the IdP.
   */
  function createUser(email: string, displayName: string) {
    return api.post<DirectoryUser>(IdentityRoutes.users, { email, displayName })
  }
  /** One user, by Keycloak external id (the only single-user fetch). */
  function getUserByExternalId(externalId: string) {
    return api.get<DirectoryUser>(IdentityRoutes.userByExternalId(externalId))
  }
  /** Roles currently assigned to a user (LOCAL id). */
  function getUserRoles(id: string) {
    return api.get<Role[]>(IdentityRoutes.userRoles(id))
  }
  /** Assign a role (idempotent — re-assign is a no-op 204). */
  function assignRole(id: string, roleKey: string) {
    return api.post<unknown>(IdentityRoutes.userRoles(id), { roleKey })
  }
  /** Revoke a role by its id (no-op when not assigned). */
  function revokeRole(id: string, roleId: string) {
    return api.del<unknown>(IdentityRoutes.revokeUserRole(id, roleId))
  }
  /** Deactivate a member (LOCAL id): signed out, every role revoked. */
  function deactivateUser(id: string) {
    return api.post<unknown>(IdentityRoutes.deactivateUser(id), {}, LIFECYCLE_WRITE)
  }
  /** Reactivate a member (LOCAL id). Roles are NOT restored. */
  function reactivateUser(id: string) {
    return api.post<unknown>(IdentityRoutes.reactivateUser(id), {}, LIFECYCLE_WRITE)
  }
  /** Delete a member (LOCAL id): removed from the IdP; past activity stays. */
  function deleteUser(id: string) {
    return api.del<unknown>(IdentityRoutes.userById(id), LIFECYCLE_WRITE)
  }
  /** Grant/revoke history, newest first. */
  function getRoleHistory(id: string) {
    return api.get<RoleHistoryEntry[]>(IdentityRoutes.userRoleHistory(id))
  }
  /** The full role catalog (cached). */
  async function listRoles() {
    if (!roleCatalog.value) roleCatalog.value = await api.get<Role[]>(IdentityRoutes.roles)
    return roleCatalog.value
  }
  /** The permission keys a role grants. */
  function getRolePermissions(key: string) {
    return api.get<string[]>(IdentityRoutes.rolePermissions(key))
  }

  // ── Role catalog mutations (Phase 2) ─────────────────────────────────────────
  async function createRole(body: { key: string, description: string | null }) {
    const created = await api.post<Role>(IdentityRoutes.roles, body)
    roleCatalog.value = null // invalidate cache
    return created
  }
  async function updateRole(key: string, description: string | null) {
    await api.put<unknown>(IdentityRoutes.roleByKey(key), { description })
    roleCatalog.value = null
  }
  async function deleteRole(key: string) {
    await api.del<unknown>(IdentityRoutes.roleByKey(key))
    roleCatalog.value = null
  }
  /** Full-replace a role's permission set. */
  function setRolePermissions(key: string, permissionKeys: string[]) {
    return api.put<unknown>(IdentityRoutes.rolePermissions(key), { permissionKeys })
  }

  // ── Permission catalog (READ-ONLY) ───────────────────────────────────────────
  // Permissions are backend-defined atoms; the UI only reads the catalog to build
  // the role editor's matrix — it does not create/edit/delete them.
  async function listPermissions() {
    if (!permissionCatalog.value) permissionCatalog.value = await api.get<Permission[]>(IdentityRoutes.permissions)
    return permissionCatalog.value
  }
  /** Trigger the async directory sync job. */
  function syncUsers() {
    return api.post<unknown>(IdentityRoutes.syncUsers, {})
  }

  return {
    listUsers,
    createUser,
    getUserByExternalId,
    getUserRoles,
    assignRole,
    revokeRole,
    deactivateUser,
    reactivateUser,
    deleteUser,
    getRoleHistory,
    listRoles,
    getRolePermissions,
    createRole,
    updateRole,
    deleteRole,
    setRolePermissions,
    listPermissions,
    syncUsers,
    computeRoleChanges,
  }
}
