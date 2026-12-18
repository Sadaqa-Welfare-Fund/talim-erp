// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'

// The identity layer's `auth.global` route middleware runs on every mounted
// route and, unmocked, calls the real `useAuth()` — which in this
// nuxt-environment sandbox never settles, hanging the whole file's
// `beforeAll` (see UserMenu.test.ts for the same fix).
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))

const setRolePermissionsMock = vi.hoisted(() => vi.fn())
const stored = vi.hoisted(() => ({ value: [] as string[] }))
const myRoles = vi.hoisted(() => ({ value: [] as string[] }))

const CATALOG = [
  { id: '1', key: 'srm.access', description: 'SRM access', isSystem: false },
  { id: '2', key: 'srm:partners.read', description: 'Read partners', isSystem: false },
  { id: '3', key: 'srm:partners.manage', description: 'Manage partners', isSystem: false },
  { id: '4', key: 'authz.read', description: 'Read authz', isSystem: false },
  { id: '5', key: 'authz.manage', description: 'Manage authz', isSystem: false },
]

mockNuxtImport('useIdentityAdmin', () => () => ({
  listRoles: async () => [{ key: 'srm-admin', description: null, isSystem: false }],
  listPermissions: async () => CATALOG,
  getRolePermissions: async () => stored.value,
  updateRole: vi.fn(),
  setRolePermissions: setRolePermissionsMock,
  deleteRole: vi.fn(),
}))
mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: () => true,
  roles: myRoles,
}))
mockNuxtImport('useAppConfirm', () => () => ({ require: vi.fn() }))
mockNuxtImport('useAppToast', () => () => ({
  success: vi.fn(), error: vi.fn(), info: vi.fn(), warn: vi.fn(),
}))
mockNuxtImport('useRoute', () => () => ({ params: { key: 'srm-admin' } }))
mockNuxtImport('definePageMeta', () => () => {})
mockNuxtImport('navigateTo', () => vi.fn())

import RolePage from '~~/layers/identity/pages/system-settings/roles/[key]/index.vue'

async function mountPage() {
  const wrapper = await mountSuspended(RolePage)
  await flushPromises()
  return wrapper
}

const saveButton = (w: Awaited<ReturnType<typeof mountPage>>) =>
  w.findAll('button').find((b) => b.text().includes('Save'))

beforeEach(() => {
  setRolePermissionsMock.mockReset()
  setRolePermissionsMock.mockResolvedValue(undefined)
  stored.value = []
  myRoles.value = []
})

describe('a role stored before the rules existed', () => {
  it('opens corrected, dirty, and says what it added', async () => {
    stored.value = ['srm:partners.manage']

    const wrapper = await mountPage()

    // Ticked, not written. The note matters as much as the correction: a page
    // that opens with unsaved changes and no explanation is indistinguishable
    // from a defect.
    expect(wrapper.text()).toContain('missing permissions it depends on')
    expect(wrapper.text()).toContain('srm:partners.read')
    expect(saveButton(wrapper)?.attributes('disabled')).toBeUndefined()
    expect(setRolePermissionsMock).not.toHaveBeenCalled()
  })

  it('opens clean when the stored set is already legal', async () => {
    stored.value = ['srm.access', 'srm:partners.read', 'srm:partners.manage']

    const wrapper = await mountPage()

    expect(wrapper.text()).not.toContain('missing permissions it depends on')
    expect(saveButton(wrapper)?.attributes('disabled')).toBeDefined()
  })
})

describe('the saved payload', () => {
  it('is closed even when the selection handed to it is not', async () => {
    stored.value = ['srm.access', 'srm:partners.read']
    const wrapper = await mountPage()

    // The selection is forced into a state the cascades would never produce.
    // That is the point: this asserts the boundary BELOW the handlers, so a
    // drift up there still cannot put an illegal set on the wire.
    //
    // An earlier version of this test seeded an illegal STORED set instead, and
    // passed while the save path did no closing at all — the load correction
    // had already produced a legal selection, so the assertion was satisfied by
    // a different mechanism than the one it named.
    ;(wrapper.vm as unknown as { selected: string[] }).selected = ['srm:partners.manage']
    await flushPromises()

    await saveButton(wrapper)!.trigger('click')
    await flushPromises()

    const sent = [...(setRolePermissionsMock.mock.calls[0]![1] as string[])].sort()
    expect(sent).toEqual(['srm.access', 'srm:partners.manage', 'srm:partners.read'])
  })
})

describe('ticking a permission', () => {
  const box = (w: Awaited<ReturnType<typeof mountPage>>, label: string) =>
    w.find(`[role="checkbox"][aria-label="${label}"]`)

  it('pulls in what it implies, and unticking read drops manage', async () => {
    stored.value = []
    const wrapper = await mountPage()

    await box(wrapper, 'Manage partners').trigger('click')
    await flushPromises()
    expect(box(wrapper, 'Manage partners').attributes('aria-checked')).toBe('true')
    expect(box(wrapper, 'Read partners').attributes('aria-checked')).toBe('true')

    await box(wrapper, 'Read partners').trigger('click')
    await flushPromises()
    expect(box(wrapper, 'Read partners').attributes('aria-checked')).toBe('false')
    expect(box(wrapper, 'Manage partners').attributes('aria-checked')).toBe('false')
  })
})

describe('editing a role you hold that carries authz.manage', () => {
  it('warns about the lockout in a live region a screen reader announces', async () => {
    myRoles.value = ['srm-admin']
    stored.value = ['authz.read', 'authz.manage']

    const wrapper = await mountPage()

    expect(wrapper.text()).toContain('could lock you out')
    const alert = wrapper.find('[role="alert"]')
    expect(alert.exists()).toBe(true)
    expect(alert.text()).toContain('could lock you out')
    expect(alert.attributes('aria-live')).toBe('assertive')
    expect(alert.attributes('aria-atomic')).toBe('true')
  })
})
