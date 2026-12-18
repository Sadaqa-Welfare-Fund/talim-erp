/**
 * Self-registers the Interaction History tile.
 *
 * RECORDS, LAST OF THE THREE. It was built into System, on the reading that
 * `AppSidebar` defines Records as "things that ATTACH to the business entities
 * rather than being one" and this attaches to nothing. Moved on request, and the
 * product reading is defensible on its own terms: Records is where a reader goes
 * for the writing ABOUT the work — notes, files, and now the record of what was
 * done — rather than for the work itself, which is Operations.
 *
 * Last rather than second, which reads as the section widening: Notes and
 * Documents are things somebody put there, and this is the trail the system kept
 * by itself.
 *
 * The section it is NOT in still matters: System is administration, where you go
 * to change something. Auditing is not administration.
 *
 * OFF THE DASHBOARD HUB either way, and not by an exclusion written anywhere:
 * the hub keeps only tiles in the default section, so carrying `section` at all
 * is what leaves it out.
 *
 * `permission`, NOT `anyPermission`, and it is the first tile in the app to use
 * the single-key field. Every module so far is a read/manage pair, so the
 * any-of gate was the only one needed. This permission has no manage half: the
 * feed writes nothing and owns no rows, and the backend carries a test
 * forbidding a manage key from ever being declared for it.
 *
 * `order: 3` — after Notes (1) and Documents (2). All three of Records now
 * declare a position, which is the only arrangement that works: the sort reads
 * an absent order as `Infinity`, so numbering one member of a section numbers
 * none. Documents carried `order: 2` beside an unnumbered Notes for a while and
 * led the section, which is the bug that fixed.
 */
import { SRM_INTERACTIONS_READ } from '~~/layers/shared/constants/srm-permissions'
import type { ModuleTile } from '~~/layers/dashboard/composables/useModules'

/**
 * Exported so the gate can be tested as data — the same reason
 * `SYSTEM_SECTION_TILES` is. A tile whose permission is only ever seen by the
 * sidebar is a tile whose permission is only ever checked in production.
 */
export const INTERACTIONS_TILE: ModuleTile = {
  key: 'interactions',
  label: 'Interaction History',
  icon: 'i-lucide-history',
  to: '/interactions',
  section: 'Records',
  order: 3,
  permission: SRM_INTERACTIONS_READ,
}

export default defineNuxtPlugin(() => {
  registerModuleTiles(INTERACTIONS_TILE)
})
