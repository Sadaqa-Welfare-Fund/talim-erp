/**
 * A user as EMBEDDED in another module's read model — `campaign.manager`,
 * `project.manager`. The read/write asymmetry is the contract's: reads carry
 * `{ id, name }`, writes take a flat `managerUserId`, exactly as `Contact`
 * carries `partner` / `partnerId`.
 *
 * Deliberately a `UserRef` rather than a shared `EntityRef`: identity owns the
 * user resource, the same reason `UserPicker` lives in this layer. `id` is the
 * LOCAL user id — the convention the audit interceptor stamps.
 */
export interface UserRef {
  id: string
  name: string
}

/** A user in the synced directory (active only, from GET /users). */
export interface DirectoryUser {
  /** LOCAL user id — drives role/history operations. */
  id: string
  /** Keycloak subject — the durable URL key for the detail page. */
  externalId: string
  username: string
  email: string | null
  firstName: string | null
  lastName: string | null
  displayName: string
  isActive: boolean
  lastSyncedUtc: string
  /** Assigned role keys, inlined by the list + single-user endpoints. */
  roles: string[]
}

/** The paged directory envelope. */
export interface UsersPage {
  items: DirectoryUser[]
  page: number
  pageSize: number
  totalCount: number
  totalPages: number
}

/** A role in the catalog / assigned to a user. */
export interface Role {
  id: string
  key: string
  description: string | null
}

/** A permission in the catalog. `isSystem` ones are backend-protected (read-only). */
export interface Permission {
  id: string
  key: string
  description: string | null
  isSystem: boolean
}

/**
 * One grant/revoke event in a user's role history, newest first. The actor is a
 * LOCAL user id (no name; there is no lookup-by-local-id endpoint) — resolved
 * best-effort against the loaded directory, else shown as an id, else "System".
 */
export interface RoleHistoryEntry {
  roleKey: string
  /**
   * ⚠ LOWERCASE ON THE WIRE — `"assigned"` / `"revoked"`.
   *
   * Declared capitalised for a while, which made the grant branch of every
   * consumer unreachable: the comparison was simply never true, so every entry
   * rendered as a revocation. Nothing failed and nothing warned, because the
   * badge is CSS-uppercased, so the only symptom was a colour, and a union
   * naming both cases looks exhaustive to a reader and to the compiler alike.
   */
  action: 'assigned' | 'revoked'
  actorUserId: string | null
  occurredUtc: string
}
