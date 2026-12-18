// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'

const access = vi.hoisted(() => ({
  id: { value: null as string | null },
  isActive: { value: true },
}))
const fetchMock = vi.hoisted(() => vi.fn())
const navigateToMock = vi.hoisted(() => vi.fn())
const routeQuery = vi.hoisted(() => ({ next: '/partners' as string }))

mockNuxtImport('useMyAccess', () => () => ({
  id: access.id,
  isActive: access.isActive,
  fetch: fetchMock,
}))
mockNuxtImport('useAuth', () => () => ({ logout: vi.fn() }))
mockNuxtImport('definePageMeta', () => () => {})
mockNuxtImport('navigateTo', () => navigateToMock)
mockNuxtImport('useRoute', () => () => ({ query: routeQuery }))

import NoAccess from '~~/layers/identity/pages/no-access.vue'
import Unavailable from '~~/layers/identity/pages/unavailable.vue'

const mountPage = (c: unknown) =>
  mountSuspended(c as never)

beforeEach(() => {
  access.id.value = 'u1'
  access.isActive.value = true
  fetchMock.mockReset()
  navigateToMock.mockReset()
  routeQuery.next = '/partners'
})

describe('the three no-entry outcomes', () => {
  it('tells a caller with no account here that none exists yet', async () => {
    access.id.value = null

    const text = (await mountPage(NoAccess)).text()

    expect(text).toContain('No account here yet')
    // NOT the revoked message: nobody took anything away.
    expect(text).not.toContain('revoked')
  })

  it('tells a deactivated caller their access was revoked', async () => {
    access.id.value = 'u1'
    access.isActive.value = false

    const text = (await mountPage(NoAccess)).text()

    expect(text).toContain('Access revoked')
    // NOT the not-provisioned message: they had an account, and saying
    // otherwise sends them to the wrong person.
    expect(text).not.toContain('No account here yet')
  })

  it('tells an account with no grants exactly that', async () => {
    const text = (await mountPage(NoAccess)).text()

    expect(text).toContain('No modules granted')
  })

  it('prefers "no account" when the caller is both unmirrored and inactive', async () => {
    access.id.value = null
    access.isActive.value = false

    const text = (await mountPage(NoAccess)).text()

    // THE ORDERING RULE. An unmirrored caller has no row, so `isActive` is a
    // default rather than a record — reading it first would describe somebody
    // who has no state to describe, and would describe them wrongly.
    expect(text).toContain('No account here yet')
    expect(text).not.toContain('Access revoked')
  })
})

describe('the unavailable state', () => {
  it('names the system as the cause, not the caller', async () => {
    const text = (await mountPage(Unavailable)).text()

    expect(text).toContain('not reachable')
  })

  it('resumes the intended path when the retry succeeds', async () => {
    fetchMock.mockResolvedValue(undefined)
    const wrapper = await mountPage(Unavailable)

    await wrapper.findAll('button').find((b) => b.text().includes('Try Again'))!.trigger('click')
    await flushPromises()

    // They were on their way somewhere. Landing on the dashboard would lose
    // the intent that started it.
    expect(navigateToMock).toHaveBeenCalledWith('/partners')
  })

  it('keeps the caller signed in when the retry fails again', async () => {
    fetchMock.mockRejectedValue(new Error('still down'))
    const wrapper = await mountPage(Unavailable)

    await wrapper.findAll('button').find((b) => b.text().includes('Try Again'))!.trigger('click')
    await flushPromises()

    // Signing them out would punish them for the backend's outage.
    expect(navigateToMock).not.toHaveBeenCalled()
    expect(wrapper.text()).toContain('Still not reachable')
  })

  it.each([
    ['//evil.example.com', 'protocol-relative, so it leaves the app'],
    ['/auth/keycloak/login', 're-enters the auth flow'],
    ['https://evil.example.com', 'not internal at all'],
  ])('refuses %s as a resume path', async (bad) => {
    routeQuery.next = bad
    fetchMock.mockResolvedValue(undefined)
    const wrapper = await mountPage(Unavailable)

    await wrapper.findAll('button').find((b) => b.text().includes('Try Again'))!.trigger('click')
    await flushPromises()

    // The same guard `handleAuthFailure` applies to its own redirect. The query
    // string is attacker-reachable, and a retry that honours it is an open
    // redirect behind a page every signed-in user can be sent to.
    expect(navigateToMock).toHaveBeenCalledWith('/')
  })
})
