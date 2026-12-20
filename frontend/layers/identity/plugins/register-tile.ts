/**
 * Registers the System section tiles. Order here is the render order in the
 * sidebar.
 *
 * BOTH GATES ADMIT `manage` AS WELL AS `read`, because manage implies read
 * everywhere else in this app and an administrator holding only the manage key
 * was being shown no entry to the page they administer.
 *
 * System Settings takes the UNION OF BOTH TABS' keys — the page admits anyone
 * holding any of the four, so the tile must offer it to the same set. Gated on
 * the roles half alone, as it was, a catalogue administrator got a page that
 * would open and nothing anywhere pointing at it.
 */
import { AUTHZ_VIEW_PERMISSIONS } from '~~/layers/identity/constants/authz-permissions'
import { srmViewPermissions } from '~~/layers/shared/composables/useSrmAccess'
import type { ModuleTile } from '~~/layers/dashboard/composables/useModules'

/**
 * Exported so the gates can be tested as data. A tile whose permissions are
 * only ever seen by the sidebar is a tile whose permissions are only ever
 * checked in production.
 */
export const SYSTEM_SECTION_TILES: ModuleTile[] = [
  {
    key: 'team-management',
    label: 'Team management',
    icon: 'i-lucide-users',
    to: '/team-management',
    section: 'System',
    anyPermission: [...AUTHZ_VIEW_PERMISSIONS],
  },
  {
    key: 'system-settings',
    label: 'System Settings',
    icon: 'i-lucide-settings',
    to: '/system-settings',
    section: 'System',
    anyPermission: [...AUTHZ_VIEW_PERMISSIONS, ...srmViewPermissions('catalogues')],
  },
]

export default defineNuxtPlugin(() => {
  registerModuleTiles(...SYSTEM_SECTION_TILES)
})
