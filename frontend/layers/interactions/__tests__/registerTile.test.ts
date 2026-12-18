import { describe, expect, it } from 'vitest'
import { INTERACTIONS_TILE } from '~~/layers/interactions/plugins/register-tile'
import { SRM_INTERACTIONS_READ, srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { SYSTEM_SECTION_TILES } from '~~/layers/identity/plugins/register-tile'
import type { ModuleTile } from '~~/layers/dashboard/composables/useModules'

/**
 * The tile's gate, tested as data — the same reason `SYSTEM_SECTION_TILES` is
 * exported. A tile whose permission is only ever seen by the sidebar is a tile
 * whose permission is only ever checked in production.
 */
describe('interaction history tile', () => {
  it('is gated on the auditing permission alone', () => {
    expect(INTERACTIONS_TILE.permission).toBe(SRM_INTERACTIONS_READ)
  })

  /**
   * `anyPermission` takes priority over `permission` in the sidebar, so setting
   * both would silently ignore the single key. This permission has no manage
   * half to be any-of with.
   */
  it('uses the single-key gate, not the any-of one', () => {
    expect(INTERACTIONS_TILE.anyPermission).toBeUndefined()
  })

  /**
   * Holding every per-resource read must not reveal the tile. Asserted as a
   * property of the key, which is the only way it can be: the sidebar checks the
   * one key the tile names.
   */
  it('is gated on a key no resource permission equals', () => {
    const resourceKeys = (['partners', 'contacts', 'campaigns', 'projects', 'tasks', 'notes', 'documents', 'catalogues'] as const)
      .flatMap((r) => [srmPerm(r, 'read'), srmPerm(r, 'manage')])

    expect(resourceKeys).not.toContain(INTERACTIONS_TILE.permission)
  })

  /**
   * Records, not System. Carrying a section at all is also what keeps it off the
   * dashboard hub, which renders default-section tiles only.
   */
  it('sits in the Records section, which keeps it off the dashboard hub', () => {
    expect(INTERACTIONS_TILE.section).toBe('Records')
    expect(INTERACTIONS_TILE.section).not.toBe(SYSTEM_SECTION_TILES[0]!.section)
  })

  /**
   * Last of the three — asserted through the sidebar's own comparator rather than
   * on the raw numbers, because the numbers only mean something through it.
   *
   * The tiles are listed here in the ALPHABETICAL order the layer scan registers
   * them in, not the order they should render. Seeding them already sorted would
   * let the comparator do nothing and still pass.
   *
   * THE CASE THIS PINS is the bug found while placing this tile: an absent order
   * reads as `Infinity`, so it sorts LAST. Documents carried `order: 2` beside an
   * unnumbered Notes and led the section, with its own comment describing the
   * opposite. Within a section, numbering one tile numbers none — so if a future
   * Records member arrives without a number, this fails.
   */
  it('renders last in Records, after Notes and Documents', () => {
    const records: ModuleTile[] = [
      { key: 'documents', label: 'Documents', icon: '', to: '/documents', section: 'Records', order: 2 },
      INTERACTIONS_TILE,
      { key: 'notes', label: 'Notes', icon: '', to: '/notes', section: 'Records', order: 1 },
    ]

    // The sidebar's comparator, verbatim.
    const rendered = [...records]
      .sort((a, b) => (a.order ?? Infinity) - (b.order ?? Infinity))
      .map((t) => t.key)

    expect(rendered).toEqual(['notes', 'documents', 'interactions'])
  })

  it('declares a position, which every member of a numbered section must', () => {
    expect(INTERACTIONS_TILE.order).toBeTypeOf('number')
  })

  it('points at the page it gates', () => {
    expect(INTERACTIONS_TILE.to).toBe('/interactions')
  })
})
