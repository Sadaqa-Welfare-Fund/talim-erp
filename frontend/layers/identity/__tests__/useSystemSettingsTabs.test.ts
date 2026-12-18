import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { mount } from '@vue/test-utils'

const { grants, navigateToMock, routePath } = vi.hoisted(() => ({
  grants: { permissions: [] as string[] },
  navigateToMock: vi.fn(),
  routePath: { value: '/system-settings/roles' },
}))

mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: (p: string) => grants.permissions.includes(p),
}))
mockNuxtImport('navigateTo', () => navigateToMock)
mockNuxtImport('useRoute', () => () => ({ path: routePath.value }))

import {
  useSystemSettingsTabs,
  systemSettingsLanding,
  systemSettingsTabGuard,
} from '~~/layers/identity/composables/useSystemSettingsTabs'
import SystemSettingsTabs from '~~/layers/identity/components/SystemSettingsTabs.vue'

const ROLES = 'authz.read'
const ROLES_MANAGE = 'authz.manage'
const CATALOGUES = 'srm:catalogues.read'
const CATALOGUES_MANAGE = 'srm:catalogues.manage'

function granting(...permissions: string[]) {
  grants.permissions = permissions
}

beforeEach(() => {
  grants.permissions = []
  navigateToMock.mockReset()
  routePath.value = '/system-settings/roles'
})

/**
 * The union admits to the page, each tab answers to its own permission, and
 * nobody lands on a tab they cannot see. Those three sentences are the whole
 * reason this page could be tabs at all — the first version of the decision said
 * two permissions demanded two surfaces.
 */
describe('useSystemSettingsTabs', () => {
  it('offers both tabs, Roles first, to a caller holding both', () => {
    granting(ROLES, CATALOGUES)
    const { tabs } = useSystemSettingsTabs()

    expect(tabs.value.map((t) => t.key)).toEqual(['roles', 'catalogues'])
  })

  it('offers only Catalogues to a caller holding only catalogue read', () => {
    granting(CATALOGUES)
    const { tabs, canSeeAny } = useSystemSettingsTabs()

    expect(tabs.value.map((t) => t.key)).toEqual(['catalogues'])
    expect(canSeeAny.value).toBe(true)
  })

  /**
   * Both halves of the same rule, and the roles half is here because it was
   * missing: the suite tested manage-implies-read for catalogues only, which is
   * precisely the asymmetry the code had.
   */
  it('counts catalogue MANAGE as access, since manage implies read', () => {
    granting(CATALOGUES_MANAGE)
    const { tabs } = useSystemSettingsTabs()

    expect(tabs.value.map((t) => t.key)).toEqual(['catalogues'])
  })

  it('counts authz MANAGE as access to Roles', () => {
    granting(ROLES_MANAGE)
    const { tabs } = useSystemSettingsTabs()

    expect(tabs.value.map((t) => t.key)).toEqual(['roles'])
  })

  it('offers only Roles to a caller holding only authz.read', () => {
    granting(ROLES)
    const { tabs } = useSystemSettingsTabs()

    expect(tabs.value.map((t) => t.key)).toEqual(['roles'])
  })

  it('offers nothing to a caller holding neither', () => {
    const { tabs, canSeeAny } = useSystemSettingsTabs()

    expect(tabs.value).toEqual([])
    expect(canSeeAny.value).toBe(false)
  })
})

/**
 * `first` is the landing rule, and a constant here would be the bug: it would
 * send a catalogues-only caller to a tab that is not in their strip.
 */
describe('the landing tab', () => {
  it('follows the tabs rather than a fixed default', () => {
    granting(CATALOGUES)
    expect(useSystemSettingsTabs().first.value).toBe('/system-settings/catalogues')
  })

  it('is Roles when both are held', () => {
    granting(ROLES, CATALOGUES)
    expect(useSystemSettingsTabs().first.value).toBe('/system-settings/roles')
  })
})

/**
 * The landing REDIRECTS from middleware. It used to redirect from the page's
 * setup, which fires a second navigation inside the first one's render and lands
 * the destination empty until a reload — invisible on a refresh, because SSR
 * turns the same call into a plain redirect. Testing it here is testing it where
 * it now runs.
 */
describe('systemSettingsLanding', () => {
  it('sends a caller to the first tab they can see', () => {
    granting(CATALOGUES)
    systemSettingsLanding()()

    expect(navigateToMock).toHaveBeenCalledWith('/system-settings/catalogues', { replace: true })
  })

  it('sends a caller holding both to Roles', () => {
    granting(ROLES, CATALOGUES)
    systemSettingsLanding()()

    expect(navigateToMock).toHaveBeenCalledWith('/system-settings/roles', { replace: true })
  })

  it('evicts a caller holding neither, and does not redirect them to a tab', () => {
    systemSettingsLanding()()

    expect(navigateToMock).toHaveBeenCalledTimes(1)
    expect(navigateToMock).toHaveBeenCalledWith('/')
  })
})

describe('systemSettingsTabGuard', () => {
  it('admits a caller to their own tab', () => {
    granting(CATALOGUES)
    systemSettingsTabGuard('catalogues')()

    expect(navigateToMock).not.toHaveBeenCalled()
  })

  it('sends a caller at the wrong tab to the one they can see, NOT to /', () => {
    granting(CATALOGUES)
    systemSettingsTabGuard('roles')()

    // The naive guard is `navigateTo('/')`, which throws a catalogues-only
    // administrator out of the surface they can use over a URL they typed.
    expect(navigateToMock).toHaveBeenCalledWith('/system-settings/catalogues')
  })

  it('sends a caller holding neither to /', () => {
    systemSettingsTabGuard('roles')()

    expect(navigateToMock).toHaveBeenCalledWith('/')
  })
})

describe('SystemSettingsTabs', () => {
  it('renders both tabs when both are visible', () => {
    granting(ROLES, CATALOGUES)
    const wrapper = mount(SystemSettingsTabs, {
      global: { stubs: { NuxtLink: { template: '<a><slot /></a>' } } },
    })

    expect(wrapper.findAll('a')).toHaveLength(2)
  })

  it('hides itself at one tab — a strip of one names the page twice', () => {
    granting(CATALOGUES)
    const wrapper = mount(SystemSettingsTabs, {
      global: { stubs: { NuxtLink: { template: '<a><slot /></a>' } } },
    })

    expect(wrapper.find('nav').exists()).toBe(false)
  })
})
