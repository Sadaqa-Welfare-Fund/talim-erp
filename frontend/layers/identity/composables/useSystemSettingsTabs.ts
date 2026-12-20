import { srmViewPermissions } from '~~/layers/shared/composables/useSrmAccess'
import { AUTHZ_VIEW_PERMISSIONS } from '~~/layers/identity/constants/authz-permissions'

/**
 * Which System Settings tabs a caller may see, and where they land.
 *
 * THE PAGE ADMITS ANYONE HOLDING EITHER PERMISSION; each tab renders only for
 * its own. Roles need authz access, catalogues catalogue access, and neither
 * implies the other.
 *
 * This was first read as a reason NOT to group them — a single guard would evict
 * a caller holding one, and an ungated strip would offer a tab that answers 403.
 * Both are true of the naive shape. The union admits, the per-tab gate hides, and
 * the objection disappears; what is left is deciding where someone lands, which
 * is the `first` below.
 *
 * A FIXED DEFAULT WOULD BE THE BUG. Landing everyone on Roles sends a
 * catalogues-only caller to a tab that is not there, and they see an empty page
 * rather than the one thing they came for.
 */
export function useSystemSettingsTabs() {
  const { hasPermission } = useMyAccess()

  /**
   * MANAGE COUNTS AS ACCESS on both tabs, and the bare read key is the bug it
   * replaces. Someone who may edit roles may certainly see them; asking for
   * `authz.read` specifically refuses an administrator the surface they
   * administer. `useSrmAccess.canRead` has always said this for SRM — this is
   * the authz family finally saying it too, through the constant that was
   * written for the purpose and never called.
   *
   * Only the WRITES ask for `manage` specifically, and they do so at their own
   * call sites rather than here.
   */
  const canSeeRoles = computed(() => AUTHZ_VIEW_PERMISSIONS.some(hasPermission))
  const canSeeCatalogues = computed(() =>
    srmViewPermissions('catalogues').some(hasPermission),
  )

  /** Tabs in order, filtered to what this caller may see. */
  const tabs = computed(() => [
    ...(canSeeRoles.value ? [{ key: 'roles', label: 'Roles', to: '/system-settings/roles' }] : []),
    ...(canSeeCatalogues.value ? [{ key: 'catalogues', label: 'Catalogues', to: '/system-settings/catalogues' }] : []),
  ])

  /** Whether this caller may reach the page at all. */
  const canSeeAny = computed(() => tabs.value.length > 0)

  /** Where a caller landing on `/system-settings` should go. */
  const first = computed(() => tabs.value[0]?.to ?? '/')

  return { tabs, canSeeAny, first, canSeeRoles, canSeeCatalogues }
}

/**
 * The `/system-settings` landing rule: evict a caller holding neither
 * permission, send everyone else to the first tab they can actually see.
 *
 * MIDDLEWARE, NOT THE PAGE'S SETUP, and that distinction was a bug before it was
 * a preference. Redirecting from `<script setup>` fires a second navigation
 * inside the first one's render, and the destination arrives with no data until
 * the caller reloads — a hard refresh hides it completely, because SSR turns the
 * same call into a plain redirect before anything renders. Decided here, the
 * destination is the only page that ever renders.
 *
 * The guard half is deliberately not `srmReadGuard('catalogues')` — that would
 * lock out the roles half of the page from anyone without catalogue access,
 * which is most people.
 */
export function systemSettingsLanding() {
  return () => {
    const { canSeeAny, first } = useSystemSettingsTabs()
    if (!canSeeAny.value) return navigateTo('/')
    return navigateTo(first.value, { replace: true })
  }
}

/**
 * Route guard for ONE tab. The union admits to the page; it does not entitle a
 * caller to every tab, so each tab still answers to its own permission.
 *
 * THE EVICTION IS THE PART WORTH READING. A caller who cannot see this tab but
 * CAN see another goes to that other tab, not to `/`. The naive guard sends them
 * home, which throws a catalogues-only administrator out of the one surface they
 * can use because they typed — or bookmarked — the roles URL. `/` is for the
 * caller who holds neither, and only for them.
 */
export function systemSettingsTabGuard(tab: 'roles' | 'catalogues') {
  return () => {
    const { tabs, first } = useSystemSettingsTabs()
    if (!tabs.value.length) return navigateTo('/')
    if (!tabs.value.some((t) => t.key === tab)) return navigateTo(first.value)
  }
}
