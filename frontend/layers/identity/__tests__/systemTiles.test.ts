import { describe, expect, it } from 'vitest'

import { SYSTEM_SECTION_TILES } from '~~/layers/identity/plugins/register-tile'
import { filterAccessibleTiles } from '~~/layers/dashboard/composables/useModules'

const visibleKeys = (...permissions: string[]) =>
  filterAccessibleTiles(SYSTEM_SECTION_TILES, (p) => permissions.includes(p)).map((t) => t.key)

/**
 * THE TILE IS THE ONLY WAY IN. The page admits anyone holding any of the four
 * keys, so a tile gated on fewer of them hides a page that would have opened —
 * which is what shipped: `authz.read` alone, leaving a catalogue administrator
 * with no entry point at all.
 */
describe('the System section tiles', () => {
  it('offers System Settings for each of the four keys ALONE', () => {
    for (const key of [
      'authz.read',
      'authz.manage',
      'srm:catalogues.read',
      'srm:catalogues.manage',
    ]) {
      expect(visibleKeys(key), key).toContain('system-settings')
    }
  })

  it('offers Team management on either authz key, and on neither catalogue key', () => {
    expect(visibleKeys('authz.read')).toContain('team-management')
    expect(visibleKeys('authz.manage')).toContain('team-management')
    expect(visibleKeys('srm:catalogues.manage')).not.toContain('team-management')
  })

  it('offers nothing to a caller holding none of them', () => {
    expect(visibleKeys()).toEqual([])
    expect(visibleKeys('srm:partners.manage')).toEqual([])
  })
})
