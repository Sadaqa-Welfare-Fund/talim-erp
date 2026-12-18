// @vitest-environment nuxt
/**
 * The campaign detail page, variant B ("Profile rail"). On a desktop the campaign's identity and
 * facts sit in a rail beside the tabs of the work under it; on a phone the identity heads the
 * page and the facts become an About tab.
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

import CampaignPage from '~~/layers/campaigns/pages/campaigns/[id]/index.vue'

const CAMPAIGN = {
  id: 'c1',
  name: 'Ramadan Appeal 2027',
  campaignType: { id: 'ct1', name: 'Seasonal appeal', code: null },
  startDate: '2027-01-15T00:00:00',
  endDate: '2027-01-29T00:00:00',
  status: { id: 'Draft', name: 'Draft', code: null },
  manager: null,
  description: null,
  tags: [],
  createdOnUtc: '2026-12-01T00:00:00Z',
}

// Boolean props declared as such, so a bare `compact` reads as true as it does in the real component.
const Identity = defineComponent({ name: 'CampaignIdentity', props: { campaign: Object, compact: Boolean }, template: '<div />' })
const Profile = defineComponent({ name: 'CampaignProfile', props: { campaign: Object }, template: '<div />' })
const Tabs = defineComponent({ name: 'CampaignDetailTabs', props: { campaign: Object, profile: Boolean }, template: '<div />' })

async function mountPage() {
  const pinia = createPinia()
  setActivePinia(pinia)
  const w = await mountSuspended(CampaignPage, {
    global: { plugins: [pinia], stubs: { CampaignIdentity: Identity, CampaignProfile: Profile, CampaignDetailTabs: Tabs } },
  })
  await flushPromises()
  return w
}

beforeEach(() => {
  getMock.mockReset()
  getMock.mockResolvedValue(CAMPAIGN)
  screen.phone = false
})

describe('campaign detail page on a desktop', () => {
  it('puts the identity and the facts in a rail beside the tabs', async () => {
    const w = await mountPage()
    const rail = w.find('[data-test="campaign-rail"]')
    expect(rail.findComponent(Identity).props('compact')).toBeFalsy()
    expect(rail.findComponent(Profile).exists()).toBe(true)
    expect(w.findComponent(Tabs).props('profile')).toBeFalsy()
  })

  it('keeps no action row above the page: the actions live in the identity', async () => {
    const w = await mountPage()
    expect(w.find('[aria-label="Change Status"]').exists()).toBe(false)
    expect(w.text()).not.toContain('Edit Campaign')
  })
})

describe('campaign detail page on a phone', () => {
  it('heads the page with the compact identity and moves the facts into an About tab', async () => {
    screen.phone = true
    const w = await mountPage()
    expect(w.find('[data-test="campaign-rail"]').exists()).toBe(false)
    expect(w.findComponent(Identity).props('compact')).toBe(true)
    expect(w.findComponent(Profile).exists()).toBe(false)
    expect(w.findComponent(Tabs).props('profile')).toBe(true)
  })
})
