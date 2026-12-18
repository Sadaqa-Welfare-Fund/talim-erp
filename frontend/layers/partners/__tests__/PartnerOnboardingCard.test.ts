// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

// See PartnerMouActions.test.ts: the global auth middleware hangs unmocked.
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))

const perms = vi.hoisted(() => ({ value: ['srm:partners.manage'] as string[] }))
const putMock = vi.hoisted(() => vi.fn())

mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: (p: string) => perms.value.includes(p),
}))
mockNuxtImport('useApi', () => () => ({ post: vi.fn(), put: putMock, get: vi.fn() }))

const DD_OPTIONS = [
  { id: 'NotStarted', name: 'Not Started' },
  { id: 'InProgress', name: 'In Progress' },
  { id: 'Approved', name: 'Approved' },
  { id: 'Rejected', name: 'Rejected' },
]
vi.mock('~~/layers/shared/composables/useCataloguesStore', () => ({
  useCataloguesStore: () => ({
    ensureLoaded: vi.fn(),
    optionsWith: () => DD_OPTIONS,
  }),
}))

import { defineComponent } from 'vue'
import PartnerOnboardingCard from '~~/layers/partners/components/PartnerOnboardingCard.vue'
import type { PartnerDetail } from '~~/layers/partners/types/partner'

interface MenuItem { label: string, disabled?: boolean, onSelect: () => void }

/**
 * UDropdownMenu portals its items only while open; the stub renders the
 * trigger and keeps `items` as a prop, so a test reads and picks the entries
 * directly (see PartnerStatusActions.test.ts).
 */
const DropdownMenuStub = defineComponent({
  name: 'UDropdownMenu',
  props: { items: { type: Array, default: () => [] } },
  setup: (_props, { slots }) => () => slots.default?.(),
})

const ref_ = (id: string, name: string) => ({ id, name, code: null })

function partner(overrides: Record<string, unknown> = {}): PartnerDetail {
  return {
    id: 'p1',
    recommendationSummary: 'Strong track record',
    redFlags: [{ id: 'rf1', name: 'Late reports' }],
    programAreaJudgements: [{ id: 'pa1', name: 'Water', role: 'RecommendedFor' }],
    servedProgramAreas: [],
    countries: [],
    tags: [],
    address: null,
    name: 'Crescent Relief Foundation',
    status: ref_('Draft', 'Draft'),
    dueDiligenceStatus: ref_('NotStarted', 'Not Started'),
    dueDiligenceChangedOnUtc: null,
    dueDiligenceChangedBy: null,
    mouSigned: false,
    mouSignedOnUtc: null,
    mouSignedBy: null,
    approvedForNewProjects: false,
    approvedOnUtc: null,
    approvedBy: null,
    createdOnUtc: '2026-11-01T10:00:00Z',
    createdBy: null,
    ...overrides,
  } as unknown as PartnerDetail
}

const onboarded = () => partner({
  status: ref_('Active', 'Active'),
  dueDiligenceStatus: ref_('Approved', 'Approved'),
  mouSigned: true,
  approvedForNewProjects: true,
})

async function mountCard(p: PartnerDetail = partner()) {
  const pinia = createPinia()
  setActivePinia(pinia)
  return mountSuspended(PartnerOnboardingCard, {
    props: { partner: p },
    global: {
      plugins: [pinia],
      stubs: {
        PartnerMouActions: { template: '<button data-action="mou">Mark MoU Signed</button>' },
        PartnerApprovalActions: { template: '<button data-action="approval">Approve for projects</button>' },
        UDropdownMenu: DropdownMenuStub,
      },
    },
  })
}

type Card = Awaited<ReturnType<typeof mountCard>>
const step = (w: Card, key: string) => w.find(`[data-step="${key}"]`)
const ddItems = (w: Card) =>
  ((w.findComponent(DropdownMenuStub).props('items') ?? []) as (MenuItem | MenuItem[])[]).flat()

beforeEach(() => {
  perms.value = ['srm:partners.manage']
  putMock.mockReset()
})

describe('PartnerOnboardingCard', () => {
  it('titles an open onboarding with its count and one segment per step', async () => {
    const w = await mountCard()

    expect(w.find('h3').text()).toBe('Onboarding')
    expect(w.find('[data-test="onboarding-count"]').text()).toBe('1 of 4')
    expect(w.findAll('[data-segment]').map((s) => s.attributes('data-segment')))
      .toEqual(['done', 'current', 'upcoming', 'upcoming'])
  })

  it('lists the four steps, labelled Done / Now / Pending, the current one marked', async () => {
    const w = await mountCard()

    expect(w.findAll('li[data-step]').map((li) => li.attributes('data-step')))
      .toEqual(['profile', 'dueDiligence', 'mou', 'approval'])
    expect(w.findAll('[data-test="step-label"]').map((l) => l.text())).toEqual(['Done', 'Now', 'Pending', 'Pending'])
    expect(step(w, 'dueDiligence').attributes('aria-current')).toBe('step')
  })

  it('draws a check in a done box and the number in an open one', async () => {
    const w = await mountCard()

    expect(step(w, 'profile').find('[data-test="step-box"]').text()).toBe('')
    expect(step(w, 'profile').find('[data-test="step-box"]').classes()).toContain('bg-emerald-500')
    expect(step(w, 'mou').find('[data-test="step-box"]').text()).toBe('3')
    expect(step(w, 'dueDiligence').find('[data-test="step-box"]').classes()).toContain('border-amber-500')
  })

  it('keeps a rejected due diligence its name, in danger tone', async () => {
    const w = await mountCard(partner({ dueDiligenceStatus: ref_('Rejected', 'Rejected') }))
    const label = step(w, 'dueDiligence').find('[data-test="step-label"]')

    expect(label.text()).toBe('Rejected')
    expect(label.classes()).toContain('text-red-600')
  })

  it('shows one meta line per step, with the vetting hint on an undecided due diligence', async () => {
    const w = await mountCard(partner({ createdBy: { id: 'u1', name: 'Amina Yusuf' } }))
    const meta = (k: string) => step(w, k).find('[data-test="step-meta"]')

    expect(meta('profile').text()).toMatch(/^Created · .+ · Amina Yusuf$/)
    expect(meta('dueDiligence').text()).toBe('Vetting legitimacy, governance and finances')
    expect(meta('mou').exists()).toBe(false)
  })

  it('stamps a decided due diligence with date and author when present', async () => {
    const w = await mountCard(onboarded())
    expect(step(w, 'dueDiligence').find('[data-test="step-meta"]').text()).toBe('Approved')

    const stamped = await mountCard(partner({
      dueDiligenceStatus: ref_('Approved', 'Approved'),
      dueDiligenceChangedOnUtc: '2026-11-05T09:00:00Z',
      dueDiligenceChangedBy: { id: 'u2', name: 'Felipe A' },
    }))
    expect(step(stamped, 'dueDiligence').find('[data-test="step-meta"]').text()).toMatch(/^Approved · .+ · Felipe A$/)
  })

  it('offers every open step its action to a manager, and the profile none', async () => {
    const w = await mountCard()

    expect(step(w, 'profile').find('button').exists()).toBe(false)
    expect(step(w, 'dueDiligence').find('button').text()).toContain('Record due diligence')
    expect(step(w, 'mou').find('[data-action="mou"]').exists()).toBe(true)
    expect(step(w, 'approval').find('[data-action="approval"]').exists()).toBe(true)
  })

  it('records due diligence from the menu, sending the rest of compliance unchanged', async () => {
    putMock.mockResolvedValue(partner({ dueDiligenceStatus: ref_('InProgress', 'In Progress') }))
    const w = await mountCard()

    expect(ddItems(w).map((i) => i.label)).toEqual(['Not Started', 'In Progress', 'Approved', 'Rejected'])
    ddItems(w).find((i) => i.label === 'In Progress')!.onSelect()

    expect(putMock).toHaveBeenCalledWith(expect.stringContaining('/compliance'), {
      dueDiligenceStatus: 'InProgress',
      recommendationSummary: 'Strong track record',
      redFlagIds: ['rf1'],
      programAreaJudgements: [{ programAreaId: 'pa1', role: 'RecommendedFor' }],
    })
  })

  it('does not offer the status the partner already holds', async () => {
    const w = await mountCard()

    expect(ddItems(w).find((i) => i.label === 'Not Started')?.disabled).toBe(true)
  })

  it('shows a reader the steps without any action', async () => {
    perms.value = ['srm:partners.read']
    const w = await mountCard()

    expect(w.findAll('li[data-step]')).toHaveLength(4)
    expect(w.findAll('li button')).toHaveLength(0)
    expect(w.findComponent(DropdownMenuStub).exists()).toBe(false)
  })

  it('reads complete once every step is done, with no actions', async () => {
    const w = await mountCard(onboarded())

    expect(w.find('h3').text()).toBe('Onboarding complete')
    expect(w.find('[data-test="onboarding-count"]').text()).toBe('4 of 4')
    expect(w.findAll('[data-test="step-label"]').map((l) => l.text())).toEqual(['Done', 'Done', 'Done', 'Done'])
    expect(w.findAll('li button')).toHaveLength(0)
  })

  it('on a phone, gives the due diligence action full width and a 44px target', async () => {
    const w = await mountCard()

    expect(step(w, 'dueDiligence').find('button').classes()).toEqual(expect.arrayContaining(['max-md:w-full', 'max-md:min-h-11']))
  })
})
