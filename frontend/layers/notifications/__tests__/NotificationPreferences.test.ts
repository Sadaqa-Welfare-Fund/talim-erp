// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

const perms = vi.hoisted(() => ({ value: [] as string[] }))
const getMock = vi.hoisted(() => vi.fn())
const putMock = vi.hoisted(() => vi.fn())

mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: (p: string) => perms.value.includes(p),
}))
mockNuxtImport('useApi', () => () => ({ get: getMock, post: vi.fn(), put: putMock }))
mockNuxtImport('definePageMeta', () => () => {})
// The identity layer's `auth.global` middleware calls the real `useAuth()`,
// which never settles in the nuxt environment (see UserMenu.test.ts).
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

import PreferencesPage from '~~/layers/notifications/pages/notifications/preferences.vue'

const ALL_CHANNELS = [
  { channel: 'Email', isEnabled: true },
  { channel: 'Sms', isEnabled: true },
  { channel: 'InApp', isEnabled: true },
]

async function mountPage(channels = ALL_CHANNELS) {
  const pinia = createPinia()
  setActivePinia(pinia)
  getMock.mockResolvedValue(channels)
  const wrapper = await mountSuspended(PreferencesPage, { global: { plugins: [pinia] } })
  await flushPromises()
  return wrapper
}

/** The switches, in the order the response listed their channels. */
function switches(wrapper: Awaited<ReturnType<typeof mountPage>>) {
  return wrapper.findAllComponents({ name: 'USwitch' })
}

beforeEach(() => {
  perms.value = ['notifications.access', 'notifications:preferences.manage']
  getMock.mockReset()
  putMock.mockReset()
  putMock.mockResolvedValue(undefined)
})

describe('notification preferences', () => {
  it('renders a control per channel the RESPONSE carries', async () => {
    // Composed from the response, not from a local enum — a channel the backend
    // stops reporting stops being offered, with no release here.
    const wrapper = await mountPage([
      { channel: 'Email', isEnabled: true },
      { channel: 'InApp', isEnabled: false },
    ])

    expect(switches(wrapper)).toHaveLength(2)
  })

  it('saves a channel the moment its switch is flipped', async () => {
    const wrapper = await mountPage()

    await switches(wrapper)[0]!.find('button').trigger('click')
    await flushPromises()

    expect(putMock).toHaveBeenCalledWith(
      expect.any(String),
      { channel: 'Email', isEnabled: false },
      { forbidden: 'soft' },
    )
  })

  it('shows SMS disabled with a reason rather than hiding it', async () => {
    const wrapper = await mountPage()

    // Three options and only one is honest: hidden makes a caller who has heard
    // SMS is coming hunt the page and conclude it is broken; enabled promises
    // delivery that never happens.
    expect(wrapper.text()).toContain('SMS')
    expect(wrapper.text()).toContain('Not available yet')
    expect(switches(wrapper)[1]!.props('disabled')).toBe(true)
  })

  it('leaves the supported channels interactive for a manager', async () => {
    const wrapper = await mountPage()

    expect(switches(wrapper)[0]!.props('disabled')).toBe(false)
    expect(switches(wrapper)[2]!.props('disabled')).toBe(false)
  })

  it('shows a reader their own settings, with nothing interactive', async () => {
    perms.value = ['notifications.access']

    const wrapper = await mountPage()

    // Their own settings are their own information: withholding the display
    // would hide the state governing their inbox from the person whose inbox
    // it is. So the values render and every control is inert.
    expect(wrapper.text()).toContain('Email')
    expect(switches(wrapper).every((s) => s.props('disabled') === true)).toBe(true)
    expect(wrapper.text()).toContain('You can see your settings but not change them')
  })

  it('says the settings govern future delivery, not history', async () => {
    const wrapper = await mountPage()

    // "Do not notify me" and "hide what I was notified about" are different
    // requests, and only the first is on offer. A caller who believes otherwise
    // thinks they are destroying a record.
    expect(wrapper.text()).toContain('does not remove anything already in your inbox')
  })
})
