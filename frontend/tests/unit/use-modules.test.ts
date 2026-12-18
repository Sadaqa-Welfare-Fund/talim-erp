import { describe, expect, it } from 'vitest'
import { filterAccessibleTiles, type ModuleTile } from '~~/layers/dashboard/composables/useModules'

// `filterAccessibleTiles` takes a PREDICATE, not a grants object — the authorization
// model is a flat permission list and the composable passes `useMyAccess().hasPermission`
// straight through (useModules.ts:65).
const has = (...granted: string[]) => (permission: string) => granted.includes(permission)
const never = () => false

const UNGATED: ModuleTile = { key: 'dash', label: 'Dashboard', icon: 'i-lucide-house', to: '/' }
const PARTNERS: ModuleTile = {
  key: 'partners',
  label: 'Partners',
  icon: 'i-lucide-building-2',
  to: '/partners',
  permission: 'srm:partners.read',
}
const PROJECTS: ModuleTile = {
  key: 'projects',
  label: 'Projects',
  icon: 'i-lucide-briefcase',
  to: '/projects',
  permission: 'srm:projects.read',
}

describe('filterAccessibleTiles', () => {
  it('keeps only tiles whose permission is granted', () => {
    const tiles = filterAccessibleTiles([PARTNERS, PROJECTS], has('srm:partners.read'))
    expect(tiles.map((t) => t.key)).toEqual(['partners'])
  })

  it('an ungated tile is always shown', () => {
    // No `permission` means scaffold that is not gated yet — never filtered out.
    expect(filterAccessibleTiles([UNGATED], never).map((t) => t.key)).toEqual(['dash'])
  })

  it('no permissions → only ungated tiles survive', () => {
    const tiles = filterAccessibleTiles([UNGATED, PARTNERS, PROJECTS], never)
    expect(tiles.map((t) => t.key)).toEqual(['dash'])
  })

  it('anyPermission matches when ANY of the keys is held', () => {
    const tile: ModuleTile = {
      key: 'system',
      label: 'System',
      icon: 'i-lucide-settings',
      to: '/system-settings',
      anyPermission: ['authz.read', 'authz.manage'],
    }
    expect(filterAccessibleTiles([tile], has('authz.manage'))).toHaveLength(1)
    expect(filterAccessibleTiles([tile], has('something.else'))).toHaveLength(0)
  })

  it('all granted → every tile survives', () => {
    const all = [UNGATED, PARTNERS, PROJECTS]
    expect(filterAccessibleTiles(all, () => true)).toHaveLength(all.length)
  })
})
