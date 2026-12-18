/**
 * Self-registers the Documents tile, the second member of the `Records` section.
 *
 * `order: 2` — Documents follows Notes, ahead of Interaction History. WITHOUT A
 * NUMBER IT WOULD LEAD: the fallback is registration order, which is layer plugin
 * order, which is the alphabetical scan of `layers/*`, and `documents` sorts
 * before `notes`. This pair is why `ModuleTile.order` exists at all — the
 * divergence `tasks/plugins/register-tile.ts` predicted would eventually arrive.
 *
 * The number alone was NOT ENOUGH, which is the part worth keeping. This tile
 * carried `order: 2` while Notes carried none, and Documents led anyway: the sort
 * reads an absent order as `Infinity`, so an unnumbered tile goes last and every
 * numbered one jumps it. Notes now declares `order: 1` and Interaction History
 * `order: 3`. Within a section, numbering one tile numbers none — every member
 * declares a position or no member does.
 *
 * GATED read-or-manage, like every module tile. It shipped UNGATED for two
 * days, and the reason is worth keeping: `srm:documents.read` did not exist yet,
 * and gating on a permission no backend grants hides a module from everyone
 * including its author. The permission exists now, so the gate closes — the
 * exact follow-up this comment promised.
 *
 * The risk runs the other way from here. If the permission turns out not to be
 * ISSUED to real tokens, Documents vanishes for everyone rather than appearing
 * for everyone. Verified against a live token before this change archives.
 *
 * The icon matches the Documents tab on all five detail strips, so the tile and
 * those tabs read as the same resource. `i-lucide-folder-open`, not the
 * `i-lucide-folder` projects uses.
 *
 * It was chosen to match the `Documents coming soon` placeholders that contact
 * and campaign carried; those are gone now, replaced by the real panel.
 */
import { srmViewPermissions } from '~~/layers/shared/composables/useSrmAccess'

export default defineNuxtPlugin(() => {
  registerModuleTiles({
    key: 'documents',
    label: 'Documents',
    icon: 'i-lucide-folder-open',
    to: '/documents',
    section: 'Records',
    order: 2,
    anyPermission: srmViewPermissions('documents'),
  })
})
