// @vitest-environment nuxt
import { afterEach, describe, expect, it, vi } from 'vitest'
import { mountSuspended, mockNuxtImport } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import UserMenu from '~~/layers/identity/components/UserMenu.vue'

const logout = vi.hoisted(() => vi.fn(async () => {}))

mockNuxtImport('useAuth', () => () => ({
  user: {
    value: {
      sub: 'u1',
      email: 'jane@talim.app',
      name: 'Jane Doe',
      preferredUsername: 'jane',
      roles: [],
      expiresAt: null,
    },
  },
  logout,
}))

/** The open menu's entries, which the dropdown portals into `document.body`. */
const menuItems = () => [...document.body.querySelectorAll<HTMLElement>('[role="menuitem"]')]

async function openMenu() {
  // Mount on an auth-exempt route so the global middleware short-circuits.
  const wrapper = await mountSuspended(UserMenu, { route: '/no-access', attachTo: document.body })
  const trigger = wrapper.find('button')
  // Opened from the keyboard: reka opens on pointerdown for a mouse, which
  // happy-dom's synthetic pointer events do not satisfy; Enter is the same
  // toggle.
  await trigger.trigger('keydown', { key: 'Enter' })
  await flushPromises()
  return wrapper
}

afterEach(() => {
  logout.mockClear()
  document.body.innerHTML = ''
})

describe('UserMenu', () => {
  it('renders the signed-in user name', async () => {
    const wrapper = await mountSuspended(UserMenu, { route: '/no-access' })
    expect(wrapper.text()).toContain('Jane Doe')
  })

  it('opens the account menu from the account row, outside the sidebar', async () => {
    const wrapper = await openMenu()

    const labels = menuItems().map((el) => el.textContent?.trim())
    expect(labels).toEqual(['jane@talim.app', 'Sign out'])
    // Portalled, so the sidebar's overflow and stacking cannot clip it.
    expect(wrapper.element.contains(menuItems()[0]!)).toBe(false)
  })

  it('signs out from the menu', async () => {
    await openMenu()

    menuItems().find((el) => el.textContent?.includes('Sign out'))!.click()
    await flushPromises()

    expect(logout).toHaveBeenCalledTimes(1)
  })
})
