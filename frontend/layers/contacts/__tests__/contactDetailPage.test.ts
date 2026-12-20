// @vitest-environment nuxt
/**
 * The contact detail page, variant A ("Profile rail"). On a desktop the contact's identity and
 * facts sit in a rail beside the tabs of work done with them; on a phone the identity heads the
 * page and the facts become the first tab.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { defineComponent } from 'vue'

const getMock = vi.hoisted(() => vi.fn())
const screen = vi.hoisted(() => ({ phone: false }))
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({ get: getMock }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true, id: { value: 'u1' } }))
mockNuxtImport('useMediaQuery', () => (q: string) => ref(q.includes('767') ? screen.phone : false))

import ContactPage from '~~/layers/contacts/pages/contacts/[id]/index.vue'

const CONTACT = {
  id: 'ct1',
  name: 'Rania Haddad',
  isActive: true,
  partner: null,
  tags: [],
  languages: [],
  additionalEmails: [],
  additionalPhones: [],
  createdOnUtc: '2026-01-01T00:00:00Z',
}

// Boolean props declared as such, so a bare `compact` reads as true as it does in the real component.
const Identity = defineComponent({ name: 'ContactIdentity', props: { contact: Object, compact: Boolean }, template: '<div />' })
const Profile = defineComponent({ name: 'ContactProfile', props: { contact: Object }, template: '<div />' })
const Tabs = defineComponent({ name: 'ContactDetailTabs', props: { contact: Object, profile: Boolean }, template: '<div />' })

async function mountPage() {
  const pinia = createPinia()
  setActivePinia(pinia)
  const w = await mountSuspended(ContactPage, {
    global: { plugins: [pinia], stubs: { ContactIdentity: Identity, ContactProfile: Profile, ContactDetailTabs: Tabs } },
  })
  await flushPromises()
  return w
}

beforeEach(() => {
  getMock.mockReset()
  getMock.mockResolvedValue(CONTACT)
  screen.phone = false
})

describe('contact detail page on a desktop', () => {
  it('puts the identity and the facts in a rail beside the tabs', async () => {
    const w = await mountPage()
    const rail = w.find('[data-test="contact-rail"]')
    expect(rail.findComponent(Identity).props('compact')).toBeFalsy()
    expect(rail.findComponent(Profile).exists()).toBe(true)
    expect(w.findComponent(Tabs).props('profile')).toBeFalsy()
  })
})

describe('contact detail page on a phone', () => {
  it('heads the page with the compact identity and moves the facts into a Profile tab', async () => {
    screen.phone = true
    const w = await mountPage()
    expect(w.find('[data-test="contact-rail"]').exists()).toBe(false)
    expect(w.findComponent(Identity).props('compact')).toBe(true)
    expect(w.findComponent(Profile).exists()).toBe(false)
    expect(w.findComponent(Tabs).props('profile')).toBe(true)
  })
})
