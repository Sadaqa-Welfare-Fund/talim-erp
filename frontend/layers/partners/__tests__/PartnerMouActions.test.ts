// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

// The identity layer's `auth.global` route middleware runs on every mounted
// route and, unmocked, calls the real `useAuth()` — which in this
// nuxt-environment sandbox never settles, hanging the whole file's
// `beforeAll` (see UserMenu.test.ts for the same fix). This component has
// nothing to do with auth; this just clears the runway so its own tests can
// mount at all.
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))

const perms = vi.hoisted(() => ({ value: ['srm:partners.manage'] as string[] }))
const postMock = vi.hoisted(() => vi.fn())
const putMock = vi.hoisted(() => vi.fn())
const confirmRequire = vi.hoisted(() => vi.fn())

mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: (p: string) => perms.value.includes(p),
}))
/**
 * BOTH VERBS ARE MOCKED, and only one of them may be used. An earlier version
 * of this file exposed `put` alone — so it could not test the verb, it could
 * only agree with whatever the component already did. The store sent `PUT`, the
 * endpoint is `POST`-only, and six green tests sat on top of a call the server
 * answers 405. A mock that offers just the method you decided on cannot fail.
 */
mockNuxtImport('useApi', () => () => ({ post: postMock, put: putMock, get: vi.fn() }))
mockNuxtImport('useAppConfirm', () => () => ({ require: confirmRequire }))

import PartnerMouActions from '~~/layers/partners/components/PartnerMouActions.vue'
import type { PartnerDetail } from '~~/layers/partners/types/partner'

function partner(overrides: Record<string, unknown> = {}): PartnerDetail {
  return {
    id: 'p1',
    name: 'Crescent Relief Foundation',
    mouSigned: false,
    mouSignedBy: null,
    mouSignedOnUtc: null,
    ...overrides,
  } as unknown as PartnerDetail
}

async function mountActions(p: PartnerDetail = partner()) {
  const pinia = createPinia()
  setActivePinia(pinia)
  return mountSuspended(PartnerMouActions, {
    props: { partner: p },
    global: { plugins: [pinia] },
  })
}

beforeEach(() => {
  perms.value = ['srm:partners.manage']
  postMock.mockReset()
  putMock.mockReset()
  postMock.mockResolvedValue(partner({ mouSigned: true }))
  confirmRequire.mockReset()
})

describe('PartnerMouActions', () => {
  it('offers the act while the MoU is unsigned', async () => {
    expect((await mountActions()).find('button').exists()).toBe(true)
  })

  it('offers nothing once signed', async () => {
    // There is no unsign. Rendering a disabled control would imply a toggle
    // that does not exist anywhere in this client.
    expect((await mountActions(partner({ mouSigned: true }))).find('button').exists()).toBe(false)
  })

  it('offers nothing to a reader', async () => {
    perms.value = ['srm:partners.read']

    expect((await mountActions()).find('button').exists()).toBe(false)
  })

  it('sends nothing until the confirmation is accepted', async () => {
    const wrapper = await mountActions()

    await wrapper.find('button').trigger('click')

    // The act cannot be undone, so the request waits behind a confirmation —
    // unlike approval, which flips back on a second click and asks nothing.
    // This is the difference the two cards' affordances have to carry.
    expect(confirmRequire).toHaveBeenCalledTimes(1)
    expect(postMock).not.toHaveBeenCalled()
  })

  it('names the partner and states the consequence in the confirmation', async () => {
    const wrapper = await mountActions()

    await wrapper.find('button').trigger('click')

    const [options] = confirmRequire.mock.calls[0]!
    expect(options.header).toContain('Crescent Relief Foundation')
    expect(options.message).toContain('cannot be undone')
  })

  it('posts to the MoU endpoint once the confirmation is accepted', async () => {
    const wrapper = await mountActions()
    await wrapper.find('button').trigger('click')

    await confirmRequire.mock.calls[0]![0].accept()

    // POST, not PUT. The endpoint registers an act rather than setting a field,
    // and takes no request type at all — a PUT answers 405.
    expect(postMock).toHaveBeenCalledTimes(1)
    expect(postMock.mock.calls[0]![0]).toBe('/api/partners/p1/mou')
    expect(putMock).not.toHaveBeenCalled()
  })

  it('sends no body', async () => {
    const wrapper = await mountActions()
    await wrapper.find('button').trigger('click')

    await confirmRequire.mock.calls[0]![0].accept()

    // The endpoint reads nothing — the timestamp and the signer are the
    // server's to decide. An empty object would read as a payload somebody
    // forgot to fill in.
    expect(postMock.mock.calls[0]!.length).toBe(1)
  })
})
