// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

// The identity layer's `auth.global` route middleware runs on every mounted
// route and, unmocked, calls the real `useAuth()` — which in this
// nuxt-environment sandbox never settles, hanging the whole file's
// `beforeAll` (see UserMenu.test.ts for the same fix).
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))

const listRoles = vi.hoisted(() => vi.fn())
const listUsers = vi.hoisted(() => vi.fn())
mockNuxtImport('useIdentityAdmin', () => () => ({
  listRoles,
  listUsers,
  createRole: vi.fn(),
  createUser: vi.fn(),
  syncUsers: vi.fn(),
}))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true }))
mockNuxtImport('useAppToast', () => () => ({
  success: vi.fn(), error: vi.fn(), info: vi.fn(), warn: vi.fn(),
}))

import RolesList from '~~/layers/identity/pages/system-settings/roles/index.vue'

/**
 * The empty slot is the whole point: a table that fails to load falls into it,
 * and the copy there decides whether the screen tells the truth.
 */
const STUBS = {
  SystemSettingsTabs: { template: '<div />' },
  AppCard: { template: '<div><slot /></div>' },
  AppEmptyState: {
    props: ['title', 'subtitle'],
    template: '<div class="empty">{{ title }}|{{ subtitle }}</div>',
  },
}

function mountRoles() {
  setActivePinia(createPinia())
  return mountSuspended(RolesList, { global: { stubs: STUBS } })
}

beforeEach(() => {
  listRoles.mockReset()
  listUsers.mockReset()
})

describe('the roles list distinguishes a failed load from an empty one', () => {
  it('says the request failed, and does not offer to create the first role', async () => {
    listRoles.mockRejectedValue(new Error('network'))

    const wrapper = await mountRoles()
    await flushPromises()

    // The invitation would be an action for a problem the reader does not have,
    // shown after the toast naming the real one has faded.
    const text = wrapper.text()
    expect(text).toContain('could not be loaded')
    expect(text).not.toContain('No roles yet')
    expect(text).not.toContain('Create a role')
  })

  it('keeps the invitation when the catalogue is genuinely empty', async () => {
    listRoles.mockResolvedValue([])

    const wrapper = await mountRoles()
    await flushPromises()

    // A successful request that returns nothing IS an empty system, and the
    // empty state is right there. The two must stay distinguishable.
    const text = wrapper.text()
    expect(text).toContain('No roles yet')
    expect(text).not.toContain('could not be loaded')
  })

  it('shows neither while the request is still in flight', async () => {
    listRoles.mockReturnValue(new Promise(() => {}))

    const wrapper = await mountRoles()
    await flushPromises()

    const text = wrapper.text()
    expect(text).not.toContain('No roles yet')
    expect(text).not.toContain('could not be loaded')
  })

  it('clears the failed state when a later load succeeds', async () => {
    listRoles.mockRejectedValueOnce(new Error('network'))
    const wrapper = await mountRoles()
    await flushPromises()
    expect(wrapper.text()).toContain('could not be loaded')

    // A retry that works must not leave the failure on screen.
    listRoles.mockResolvedValue([])
    await (wrapper.vm as unknown as { load: () => Promise<void> }).load?.()
    await flushPromises()

    expect(wrapper.text()).not.toContain('could not be loaded')
  })
})
