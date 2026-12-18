export interface ModuleTile {
  key: string
  label: string
  icon: string
  to: string
  /**
   * Backend permission that gates visibility, matching the SRM model of a
   * single `srm` module with granular permissions (e.g. `srm:partners.read`).
   * Omit to always show the tile (scaffold with no backend gate yet). When set,
   * the tile shows only when the user holds that permission.
   */
  permission?: string
  /**
   * Any-of permissions — the tile shows if the caller holds AT LEAST ONE. Used
   * for read-or-manage visibility (`manage` takes precedence over `read`), e.g.
   * `[srm:partners.read, srm:partners.manage]`. Takes priority over `permission`.
   */
  anyPermission?: string[]
  /**
   * Sidebar section this tile belongs to. Omit for the default `Operations`
   * group (the modules). `System` (Team management, settings) renders in its own
   * group pinned to the bottom of the sidebar and is kept off the dashboard hub.
   */
  section?: string
  /**
   * Position WITHIN the section. Lower renders first. Omit to fall back to
   * registration order, which is layer plugin order, which is the alphabetical
   * scan of `layers/*`.
   *
   * SET IT ONLY WHERE THE ALPHABET IS WRONG. Operations relies on the fallback
   * and happens to be correct — campaigns, contacts, partners, projects, tasks
   * is both alphabetical and the wanted order. Numbering all of them to say so
   * would be eleven constants asserting what already happens.
   *
   * `Records` is where it broke: `documents` sorts BEFORE `notes`, and Notes is
   * wanted first. That is the case `tasks/plugins/register-tile.ts` predicted
   * when it wrote "the day a desired order diverges from the alphabet,
   * `ModuleTile` needs an `order?: number` — not a workaround here". This is the
   * field, added on that day.
   *
   * Ties and unset values keep registration order: the sort is stable.
   */
  order?: number
}

/** The default section for a tile with none set. */
export const DEFAULT_SECTION = 'Operations'

/**
 * Shared registry of module hub tiles. Each module layer self-registers its tile
 * from its own plugin via `registerModuleTiles(...)`, so adding a module never
 * requires editing the dashboard layer (avoids a central list + merge contention).
 * The foundation ships with none — the hub shows the empty state until a module registers.
 */
export function useModuleTiles() {
  return useState<ModuleTile[]>('module-tiles', () => [])
}

export function registerModuleTiles(...tiles: ModuleTile[]): void {
  const registry = useModuleTiles()
  for (const tile of tiles) {
    if (!registry.value.some((t) => t.key === tile.key)) registry.value.push(tile)
  }
}

/**
 * Pure: keep only tiles the caller may see. A tile with no `permission` is always
 * shown (ungated scaffold); a tile with a `permission` shows only when `has`
 * returns true for it.
 */
export function filterAccessibleTiles(
  tiles: ModuleTile[],
  has: (permission: string) => boolean,
): ModuleTile[] {
  return tiles.filter((t) => {
    if (t.anyPermission?.length) return t.anyPermission.some(has)
    return !t.permission || has(t.permission)
  })
}

export function useModules() {
  const { hasPermission } = useMyAccess()
  const registry = useModuleTiles()
  const tiles = computed(() => filterAccessibleTiles(registry.value, hasPermission))
  return { tiles }
}
