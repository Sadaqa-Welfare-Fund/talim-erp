// @vitest-environment nuxt
/**
 * The partner detail page, shaped like the project page: Edit at the top right,
 * then a sticky profile rail beside the tabs. The rail holds, in order, the
 * status strip, the identity, Change status beside the assessment readout, the
 * onboarding, the reach and the tags. Program areas and languages live in Overview → Details.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { defineComponent } from 'vue'

const getMock = vi.hoisted(() => vi.fn())
const canManage = vi.hoisted(() => ({ value: true }))
const screen = vi.hoisted(() => ({ phone: false }))
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({ get: getMock }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => canManage.value, id: { value: 'u1' } }))
mockNuxtImport('useMediaQuery', () => (q: string) => ref(q.includes('767') ? screen.phone : false))

import PartnerPage from '~~/layers/partners/pages/partners/[id]/index.vue'
import { partnerDetail } from './fixtures/partner-detail'

const stub = (name: string, test: string) =>
  defineComponent({ name, props: ['partner'], template: `<div data-stub="${test}" />` })

const Strip = stub('PartnerStatusStrip', 'strip')
// Boolean props declared as such, so a bare `compact` reads as true as it does in the real component.
const Identity = defineComponent({ name: 'PartnerIdentity', props: { partner: Object, compact: Boolean }, template: '<div data-stub="identity" />' })
const StatusActions = stub('PartnerStatusActions', 'status-actions')
const Score = defineComponent({ name: 'PartnerAssessmentScore', props: { score: { type: Number, default: null } }, template: '<div data-stub="score" />' })
const Onboarding = stub('PartnerOnboardingCard', 'onboarding')
const Reach = stub('PartnerReach', 'reach')
const Tags = stub('PartnerTags', 'tags')
const Tabs = defineComponent({ name: 'PartnerDetailTabs', props: { partner: Object, compact: Boolean }, template: '<div data-stub="tabs" />' })

async function mountPage() {
  const pinia = createPinia()
  setActivePinia(pinia)
  const w = await mountSuspended(PartnerPage, {
    global: {
      plugins: [pinia],
      stubs: {
        PartnerStatusStrip: Strip,
        PartnerIdentity: Identity,
        PartnerStatusActions: StatusActions,
        PartnerAssessmentScore: Score,
        PartnerOnboardingCard: Onboarding,
        PartnerReach: Reach,
        PartnerTags: Tags,
        PartnerDetailTabs: Tabs,
      },
    },
  })
  await flushPromises()
  return w
}

beforeEach(() => {
  getMock.mockReset()
  getMock.mockResolvedValue(partnerDetail({ assessmentScore: 4.2 }))
  canManage.value = true
  screen.phone = false
})

describe('partner detail page', () => {
  it('puts the profile in a labelled rail beside the tabs', async () => {
    const w = await mountPage()
    const rail = w.find('[data-test="partner-rail"]')

    expect(rail.element.tagName).toBe('ASIDE')
    expect(rail.attributes('aria-label')).toBe('Partner profile')
    expect(rail.find('[data-stub="tabs"]').exists()).toBe(false)
    expect(w.find('[data-stub="tabs"]').exists()).toBe(true)
  })

  it('orders the rail: strip, identity, change status, assessment, onboarding, reach, tags', async () => {
    const rail = (await mountPage()).find('[data-test="partner-rail"]').html()
    const order = ['strip', 'identity', 'status-actions', 'score', 'onboarding', 'reach', 'tags']
      .map((s) => rail.indexOf(`data-stub="${s}"`))

    expect(order.every((at) => at >= 0)).toBe(true)
    expect([...order].sort((a, b) => a - b)).toEqual(order)
  })

  it('ends the rail at the tags — the parked facts moved to Overview', async () => {
    const rail = (await mountPage()).find('[data-test="partner-rail"]')

    // Rendered unstubbed it would print its headings; the component is gone.
    expect(rail.text()).not.toContain('Program Areas')
    expect(rail.text()).not.toContain('Languages')
    expect(rail.html()).not.toContain('PartnerRailFacts')
  })

  it('puts the tags in the rail, in their own divided section, once', async () => {
    const w = await mountPage()
    const rail = w.find('[data-test="partner-rail"]')

    expect(w.findAllComponents(Tags)).toHaveLength(1)
    // The divider rides on the section itself, not a wrapper: a reader with no
    // tags gets no section, and an empty wrapper would leave a stray rule.
    const tags = rail.findComponent(Tags)
    expect(tags.exists()).toBe(true)
    expect(tags.classes()).toEqual(expect.arrayContaining(['border-t', 'px-5']))
  })

  it('hands the assessment readout the partner\'s score', async () => {
    expect((await mountPage()).findComponent(Score).props('score')).toBe(4.2)
  })

  it('shows the onboarding once, in the rail — no right column', async () => {
    const w = await mountPage()

    expect(w.findAllComponents(Onboarding)).toHaveLength(1)
    expect(w.find('[data-test="partner-rail"]').findComponent(Onboarding).exists()).toBe(true)
  })

  it('puts Edit partner at the top right, outside the rail', async () => {
    const w = await mountPage()
    const actions = w.find('[data-test="partner-page-actions"]')

    expect(actions.find('a[href="/partners/p1/edit"]').text()).toContain('Edit partner')
    expect(w.find('[data-test="partner-rail"]').find('[data-test="partner-page-actions"]').exists()).toBe(false)
    expect(actions.find('[data-stub="status-actions"]').exists()).toBe(false)
  })

  it('offers a reader no edit and no change of status', async () => {
    canManage.value = false
    const w = await mountPage()

    expect(w.find('[data-test="partner-page-actions"]').exists()).toBe(false)
    expect(w.find('[data-stub="status-actions"]').exists()).toBe(false)
    // The readout is not an action: a reader still sees it.
    expect(w.find('[data-stub="score"]').exists()).toBe(true)
  })
})

describe('partner detail page on a phone', () => {
  beforeEach(() => { screen.phone = true })

  it('heads the page with the status strip and the compact identity, then compact tabs — no rail', async () => {
    const w = await mountPage()
    const html = w.html()

    expect(w.find('[data-test="partner-rail"]').exists()).toBe(false)
    expect(w.findComponent(Identity).props('compact')).toBe(true)
    expect(w.findComponent(Tabs).props('compact')).toBe(true)
    const at = (s: string) => html.indexOf(`data-stub="${s}"`)
    expect(at('strip')).toBeGreaterThanOrEqual(0)
    expect(at('identity')).toBeGreaterThan(at('strip'))
    expect(at('tabs')).toBeGreaterThan(at('identity'))
  })

  it('leaves the other rail blocks to the Overview tab, not the page', async () => {
    const w = await mountPage()

    for (const s of ['score', 'onboarding', 'reach', 'tags'])
      expect(w.find(`[data-stub="${s}"]`).exists()).toBe(false)
  })

  it('offers no Edit and no Change status, even to a manager', async () => {
    const w = await mountPage()

    expect(w.find('[data-test="partner-page-actions"]').exists()).toBe(false)
    expect(w.find('[data-stub="status-actions"]').exists()).toBe(false)
  })
})

describe('partner detail page on a desktop', () => {
  it('hands the identity and the tabs their full, non-compact form', async () => {
    const w = await mountPage()

    expect(w.findComponent(Identity).props('compact')).toBe(false)
    expect(w.findComponent(Tabs).props('compact')).toBe(false)
  })
})
