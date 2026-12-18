/**
 * Typed SRM permission keys, mirroring the backend `SrmPermissions`
 * (Services/Talim.Erp.Srm/Infrastructure/Authorization/SrmPermissions.cs). The
 * backend maps Keycloak roles → flat permission strings in the shape
 * `srm:<resource>.<action>`, plus a module-access key `srm.access`. Use
 * `srmPerm(...)` at call sites (with `useMyAccess().hasPermission`) instead of
 * inline strings so a typo fails at compile time.
 */

export type SrmResource =
  | 'partners'
  | 'contacts'
  | 'projects'
  | 'campaigns'
  | 'tasks'
  | 'notes'
  | 'documents'
  | 'catalogues'
export type SrmAction = 'read' | 'manage'

/** Builds the canonical `srm:<resource>.<action>` permission key. */
export function srmPerm(resource: SrmResource, action: SrmAction): string {
  return `srm:${resource}.${action}`
}

/** Module-access key — note the different shape (dot, no resource). */
export const SRM_ACCESS = 'srm.access'

/**
 * The system-wide interaction feed and its action catalogue.
 *
 * A STANDALONE CONSTANT, NOT AN `SrmResource`, and the distinction is the point
 * of this file. `SrmResource` + `SrmAction` exist so `srmPerm(...)` can only
 * build keys that exist — "a typo fails at compile time". Adding `interactions`
 * to that union would make `srmPerm('interactions', 'manage')` compile and
 * return a key the backend has a test forbidding it to ever declare: the feed
 * writes nothing and owns no rows, so there is nothing for a manage half to
 * permit.
 *
 * `SRM_ACCESS` above is already the exception in this file for having a shape
 * the pair does not fit. This is the second, for a different reason.
 *
 * AN AUDITING RIGHT, IMPLIED BY NOTHING. The feed aggregates rows describing
 * records a caller may not be entitled to open, so holding every per-resource
 * read does not grant it. That is why `useSrmAccess` — which is built entirely
 * around the read/manage pair — is not the right gate here, and why the tile
 * uses `ModuleTile.permission` (one key) rather than `anyPermission`.
 *
 * The consequence shows up on the page itself: a reader can legitimately see
 * that a partner was edited without being able to open that partner, so the
 * feed's links are gated per module on top of this key.
 */
export const SRM_INTERACTIONS_READ = 'srm:interactions.read'
