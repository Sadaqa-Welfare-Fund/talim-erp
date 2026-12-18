import { srmPerm, type SrmResource } from '~~/layers/shared/constants/srm-permissions'

/**
 * SRM read/manage access, with `manage` taking PRECEDENCE over `read`:
 *   - manage  → can do everything (implies read).
 *   - read    → view only.
 *   - neither → cannot see the resource at all.
 *
 * So `canRead` is `read OR manage` and gates VISIBILITY (nav tiles, list/detail
 * pages); `canManage` gates ACTIONS (create, edit, status, …).
 */
export function useSrmAccess() {
  const { hasPermission } = useMyAccess()
  const canManage = (resource: SrmResource): boolean => hasPermission(srmPerm(resource, 'manage'))
  const canRead = (resource: SrmResource): boolean => canManage(resource) || hasPermission(srmPerm(resource, 'read'))
  return { canRead, canManage }
}

/** The permission keys that grant VISIBILITY of a resource (read OR manage). */
export function srmViewPermissions(resource: SrmResource): string[] {
  return [srmPerm(resource, 'read'), srmPerm(resource, 'manage')]
}

/** Route guard: allow only if the caller can VIEW the resource (read||manage). */
export function srmReadGuard(resource: SrmResource) {
  return () => {
    const { canRead } = useSrmAccess()
    if (!canRead(resource)) return navigateTo('/')
  }
}

/** Route guard: allow only if the caller can MANAGE; otherwise back to the list. */
export function srmManageGuard(resource: SrmResource) {
  return () => {
    const { canManage } = useSrmAccess()
    if (!canManage(resource)) return navigateTo(`/${resource}`)
  }
}
