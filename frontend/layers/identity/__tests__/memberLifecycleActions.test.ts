// @vitest-environment nuxt
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import type { AppConfirmOptions } from '~~/layers/shared/composables/useAppConfirm'
import type { DirectoryUser, Role } from '~~/layers/identity/types/access'

/**
 * The member page's lifecycle actions: which ones it offers, what each confirm
 * says, the LOCAL id each call carries, and what the page looks like after.
 */

// The identity layer's `auth.global` route middleware runs on every mounted
// route and, unmocked, calls the real `useAuth()`, which never settles here.
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const ADMIN_ROLE: Role = { id: 'r1', key: 'srm-admin', description: null }

function member(overrides: Partial<DirectoryUser> = {}): DirectoryUser {
  return {
    id: 'L1',
    externalId: 'ext-1',
    username: 'ana',
    email: 'ana@example.org',
    firstName: 'Ana',
    lastName: 'Lima',
    displayName: 'Ana Lima',
    isActive: true,
    lastSyncedUtc: '2026-12-01T00:00:00Z',
    roles: [],
    ...overrides,
  }
}

const api = vi.hoisted(() => ({
  getUserByExternalId: vi.fn(),
  getUserRoles: vi.fn(),
  getRoleHistory: vi.fn(),
  deactivateUser: vi.fn(),
  reactivateUser: vi.fn(),
  deleteUser: vi.fn(),
  assignRole: vi.fn(),
}))
mockNuxtImport('useIdentityAdmin', () => () => ({
  ...api,
  revokeRole: vi.fn(),
  listRoles: async () => [{ id: 'r1', key: 'srm-admin', description: null }],
  listPermissions: async () => [],
  getRolePermissions: async () => [],
  computeRoleChanges: (current: string[], desired: string[]) => ({
    assign: desired.filter((k) => !current.includes(k)),
    revoke: current.filter((k) => !desired.includes(k)),
  }),
}))

const access = vi.hoisted(() => ({ manage: true, me: 'ext-admin' }))
mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: () => access.manage,
  externalId: { value: access.me },
}))

const confirmRequire = vi.hoisted(() => vi.fn())
mockNuxtImport('useAppConfirm', () => () => ({ require: confirmRequire }))

const toast = vi.hoisted(() => ({ success: vi.fn(), error: vi.fn(), info: vi.fn(), warn: vi.fn() }))
mockNuxtImport('useAppToast', () => () => toast)

const navigateToMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useRoute', () => () => ({ params: { externalId: 'ext-1' } }))
mockNuxtImport('definePageMeta', () => () => {})
mockNuxtImport('navigateTo', () => navigateToMock)

import MemberPage from '~~/layers/identity/pages/team-management/[externalId]/index.vue'

async function mountPage() {
  const wrapper = await mountSuspended(MemberPage)
  await flushPromises()
  return wrapper
}
type Wrapper = Awaited<ReturnType<typeof mountPage>>

const button = (w: Wrapper, label: string) => w.findAll('button').find((b) => b.text() === label)
const lastConfirm = (): AppConfirmOptions => confirmRequire.mock.calls.at(-1)![0]

beforeEach(() => {
  for (const fn of Object.values(api)) fn.mockReset()
  for (const fn of Object.values(toast)) fn.mockReset()
  confirmRequire.mockReset()
  navigateToMock.mockReset()
  access.manage = true
  access.me = 'ext-admin'
  api.getUserByExternalId.mockResolvedValue(member())
  api.getUserRoles.mockResolvedValue([ADMIN_ROLE])
  api.getRoleHistory.mockResolvedValue([])
  for (const fn of [api.deactivateUser, api.reactivateUser, api.deleteUser]) fn.mockResolvedValue(undefined)
})

describe('which actions the member page offers', () => {
  it('offers Deactivate and Delete for an active member', async () => {
    const w = await mountPage()
    expect(button(w, 'Deactivate')).toBeDefined()
    expect(button(w, 'Delete')).toBeDefined()
    expect(button(w, 'Reactivate')).toBeUndefined()
  })

  it('offers Reactivate and Delete for an inactive member', async () => {
    api.getUserByExternalId.mockResolvedValue(member({ isActive: false }))
    api.getUserRoles.mockResolvedValue([])
    const w = await mountPage()
    expect(button(w, 'Reactivate')).toBeDefined()
    expect(button(w, 'Delete')).toBeDefined()
    expect(button(w, 'Deactivate')).toBeUndefined()
  })

  it('offers nothing without authz.manage', async () => {
    access.manage = false
    const w = await mountPage()
    expect(button(w, 'Deactivate')).toBeUndefined()
    expect(button(w, 'Delete')).toBeUndefined()
  })

  it('shows them disabled on yourself, with the reason', async () => {
    access.me = 'ext-1'
    const w = await mountPage()
    expect(button(w, 'Deactivate')!.attributes('disabled')).toBeDefined()
    expect(button(w, 'Delete')!.attributes('disabled')).toBeDefined()
    expect(w.text()).toContain("You can't deactivate or delete yourself.")
    await button(w, 'Delete')!.trigger('click')
    expect(confirmRequire).not.toHaveBeenCalled()
  })
})

describe('deactivate', () => {
  it('asks with a warning confirm', async () => {
    const w = await mountPage()
    await button(w, 'Deactivate')!.trigger('click')

    const c = lastConfirm()
    expect(c.header).toBe('Deactivate Ana Lima?')
    expect(c.acceptLabel).toBe('Deactivate')
    expect(c.acceptProps?.severity).toBe('warn')
    expect(c.message).toContain('All roles will be removed')
    expect(api.deactivateUser).not.toHaveBeenCalled()
  })

  it('calls by LOCAL id and shows the refreshed member, roles gone', async () => {
    const w = await mountPage()
    await button(w, 'Deactivate')!.trigger('click')
    api.getUserByExternalId.mockResolvedValue(member({ isActive: false }))
    api.getUserRoles.mockResolvedValue([])

    await lastConfirm().accept!()
    await flushPromises()

    expect(api.deactivateUser).toHaveBeenCalledWith('L1')
    expect(api.getUserByExternalId).toHaveBeenCalledTimes(2)
    expect(api.getUserRoles).toHaveBeenCalledTimes(2)
    expect(toast.success).toHaveBeenCalledWith('Member deactivated', 'Ana Lima')
    expect(button(w, 'Reactivate')).toBeDefined()
    expect(w.find('[aria-label="srm-admin"]').attributes('data-state')).not.toBe('checked')
    expect(button(w, 'Save Changes')!.attributes('disabled')).toBeDefined()
  })

  it('keeps the tabs mounted while the member is refetched (no page spinner)', async () => {
    const w = await mountPage()
    await button(w, 'Deactivate')!.trigger('click')
    let release!: (u: DirectoryUser) => void
    api.getUserByExternalId.mockReturnValue(new Promise((r) => { release = r }))

    const done = lastConfirm().accept!()
    await flushPromises()
    expect(w.find('[aria-label="srm-admin"]').exists()).toBe(true)

    release(member({ isActive: false }))
    await done
  })
})

describe('delete', () => {
  it('asks with a danger confirm, deletes by LOCAL id, and leaves for the list', async () => {
    const w = await mountPage()
    await button(w, 'Delete')!.trigger('click')

    const c = lastConfirm()
    expect(c.header).toBe('Delete Ana Lima?')
    expect(c.acceptLabel).toBe('Delete member')
    expect(c.acceptProps?.severity).toBe('danger')
    expect(c.message).toContain("This can't be undone.")

    await c.accept!()
    await flushPromises()

    expect(api.deleteUser).toHaveBeenCalledWith('L1')
    expect(toast.success).toHaveBeenCalledWith('Member deleted', 'Ana Lima')
    expect(navigateToMock).toHaveBeenCalledWith('/team-management', { replace: true })
  })

  it("repeats the server's refusal and stays on the page", async () => {
    api.deleteUser.mockRejectedValue({
      status: 409,
      data: { detail: 'This is the last active member who can manage access.' },
    })
    const w = await mountPage()
    await button(w, 'Delete')!.trigger('click')

    await lastConfirm().accept!()
    await flushPromises()

    expect(toast.error).toHaveBeenCalledWith(
      "Couldn't delete Ana Lima",
      'This is the last active member who can manage access.',
    )
    expect(navigateToMock).not.toHaveBeenCalled()
    expect(button(w, 'Delete')!.attributes('disabled')).toBeUndefined()
  })

  it('goes back to the list when the member is already gone (404)', async () => {
    api.deleteUser.mockRejectedValue({ status: 404, data: {} })
    const w = await mountPage()
    await button(w, 'Delete')!.trigger('click')

    await lastConfirm().accept!()
    await flushPromises()

    expect(navigateToMock).toHaveBeenCalledWith('/team-management', { replace: true })
    expect(toast.error).not.toHaveBeenCalled()
  })

  it('ignores a second accept while the first is in flight', async () => {
    let release!: () => void
    api.deleteUser.mockReturnValue(new Promise<void>((r) => { release = r }))
    const w = await mountPage()
    await button(w, 'Delete')!.trigger('click')

    const first = lastConfirm().accept!()
    const second = lastConfirm().accept!()
    release()
    await Promise.all([first, second])

    expect(api.deleteUser).toHaveBeenCalledTimes(1)
  })
})

describe('reactivate', () => {
  it('runs without a confirm and says roles must be reassigned', async () => {
    api.getUserByExternalId.mockResolvedValue(member({ isActive: false }))
    api.getUserRoles.mockResolvedValue([])
    const w = await mountPage()

    await button(w, 'Reactivate')!.trigger('click')
    await flushPromises()

    expect(confirmRequire).not.toHaveBeenCalled()
    expect(api.reactivateUser).toHaveBeenCalledWith('L1')
    expect(toast.success).toHaveBeenCalledWith('Member reactivated', 'Assign roles to restore their access.')
  })
})

describe('the shared lock', () => {
  it('disables Save while an action is pending, even with unsaved role changes', async () => {
    api.getUserRoles.mockResolvedValue([])
    let release!: () => void
    api.deactivateUser.mockReturnValue(new Promise<void>((r) => { release = r }))
    const w = await mountPage()
    await w.find('[aria-label="srm-admin"]').trigger('click')
    expect(button(w, 'Save Changes')!.attributes('disabled')).toBeUndefined()

    await button(w, 'Deactivate')!.trigger('click')
    const done = lastConfirm().accept!()
    await flushPromises()

    expect(button(w, 'Save Changes')!.attributes('disabled')).toBeDefined()
    release()
    await done
  })
})

describe('role checkboxes', () => {
  it('are disabled for an inactive member, with the reason', async () => {
    api.getUserByExternalId.mockResolvedValue(member({ isActive: false }))
    api.getUserRoles.mockResolvedValue([])
    const w = await mountPage()

    expect(w.find('[aria-label="srm-admin"]').attributes('disabled')).toBeDefined()
    expect(w.text()).toContain('Reactivate to assign roles.')
  })

  it('still explain the self-lock on your own held role', async () => {
    access.me = 'ext-1'
    const w = await mountPage()

    expect(w.find('[aria-label="srm-admin"]').attributes('disabled')).toBeDefined()
    expect(w.text()).toContain("You can't remove your own role.")
  })

  it('are enabled for an active member, with no reason', async () => {
    const w = await mountPage()

    expect(w.find('[aria-label="srm-admin"]').attributes('disabled')).toBeUndefined()
    expect(w.text()).not.toContain('Reactivate to assign roles.')
    expect(w.text()).not.toContain("You can't remove your own role.")
  })
})
