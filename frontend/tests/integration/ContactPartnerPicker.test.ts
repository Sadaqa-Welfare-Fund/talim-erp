// @vitest-environment nuxt
import { describe, expect, it, vi } from 'vitest'
import { mountSuspended, mockNuxtImport } from '@nuxt/test-utils/runtime'
import ContactPartnerPicker from '~~/layers/contacts/components/ContactPartnerPicker.vue'

/**
 * Covers the GATED path only, and deliberately so.
 *
 * The enabled path would need the caller to hold `srm:partners.read`, which means
 * stubbing `useMyAccess` — and Nuxt's own boot (auth.global) calls that, so any
 * stub of it deadlocks `setupNuxt` before a single test runs. Mocking
 * `useSrmAccess` instead hits the same wall, because the generated route modules
 * import its guards. The default test session carries NO grants, which is exactly
 * the state this test needs, so it asserts the gate closed without mocking authz
 * at all. The enabled path is covered where it is cheap and exact: the pure
 * `hasPermission` unit tests, and `useApi`'s soft-403 contract.
 */
const apiGetMock = vi.hoisted(() => vi.fn())

mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))
mockNuxtImport('useApi', () => () => ({ get: apiGetMock }))

describe('ContactPartnerPicker permission gate', () => {
  it('with no partner view access: disabled, hinted, and never fetches', async () => {
    apiGetMock.mockReset()
    const wrapper = await mountSuspended(ContactPartnerPicker, { route: '/no-access' })

    expect(wrapper.find('input').attributes('disabled')).toBeDefined()
    expect(wrapper.text()).toContain('do not have access to view partners')

    // The trigger in production is OPENING the dropdown (its chevron), not
    // just typing. That is what made the un-gated version so destructive: one
    // click on the field was enough to 403 and lose the draft.
    await wrapper.find('input').trigger('focus')
    wrapper.findComponent({ name: 'UInputMenu' }).vm.$emit('update:open', true)
    wrapper.findComponent({ name: 'UInputMenu' }).vm.$emit('update:searchTerm', 'ac')
    await new Promise((r) => setTimeout(r, 400)) // past the 300ms debounce
    expect(apiGetMock).not.toHaveBeenCalled()
  })

  it('keeps the surrounding form usable — the hint says the contact still saves', async () => {
    const wrapper = await mountSuspended(ContactPartnerPicker, { route: '/no-access' })
    expect(wrapper.text()).toContain('The rest of the form works')
  })
})
