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

const perms = vi.hoisted(() => ({ value: [] as string[] }))
mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: (p: string) => perms.value.includes(p),
}))

import PartnerCompliancePanel from '~~/layers/partners/components/PartnerCompliancePanel.vue'
import type { PartnerDetail } from '~~/layers/partners/types/partner'

const ref_ = (id: string, name: string) => ({ id, name, code: null })

function partner(overrides: Record<string, unknown> = {}): PartnerDetail {
  return {
    id: 'p1',
    name: 'Crescent Relief Foundation',
    website: null,
    email: null,
    phone: null,
    address: null,
    partnerType: ref_('t-ngo', 'NGO'),
    status: ref_('Active', 'Active'),
    riskLevel: ref_('Low', 'Low'),
    dueDiligenceStatus: ref_('Approved', 'Approved'),
    mouSigned: false,
    approvedForNewProjects: false,
    recommendationSummary: null,
    countries: [],
    languages: [],
    servedProgramAreas: [],
    programAreaJudgements: [],
    redFlags: [],
    tags: [],
    bankAccounts: [],
    primaryContact: null,
    assessmentScore: null,
    createdOnUtc: '2026-01-01T00:00:00Z',
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    dueDiligenceChangedOnUtc: null,
    dueDiligenceChangedBy: null,
    approvedOnUtc: null,
    approvedBy: null,
    approvalReason: null,
    mouSignedOnUtc: null,
    mouSignedBy: null,
    ...overrides,
  } as unknown as PartnerDetail
}

/**
 * The three controls are stubbed. Each is tested where it lives — this file is
 * about what the RECORD says, and mounting the real ones would drag a store, a
 * catalogue fetch and a confirmation service into every assertion about a card.
 * The stubs still prove PRESENCE, which is what the permission tests need.
 */
const CONTROL_STUBS = {
  PartnerApprovalActions: { template: '<button data-test="approval-control" />' },
  PartnerMouActions: { template: '<button data-test="mou-control" />' },
  PartnerComplianceModal: { template: '<div data-test="compliance-modal" />' },
  AppStatusChip: { props: ['label'], template: '<span>{{ label }}</span>' },
}

async function mountPanel(p: PartnerDetail) {
  const pinia = createPinia()
  setActivePinia(pinia)
  return mountSuspended(PartnerCompliancePanel, {
    props: { partner: p },
    global: { plugins: [pinia], stubs: CONTROL_STUBS },
  })
}

beforeEach(() => {
  perms.value = ['srm:partners.read', 'srm:partners.manage']
})

describe('PartnerCompliancePanel', () => {
  it('holds the read side of the compliance write', async () => {
    const text = (await mountPanel(partner({
      dueDiligenceStatus: ref_('NotStarted', 'Not Started'),
      riskLevel: ref_('High', 'High'),
      redFlags: [ref_('f1', 'Financial Irregularity')],
    }))).text()

    expect(text).toContain('Not Started')
    expect(text).toContain('High')
    expect(text).toContain('Financial Irregularity')
  })

  it('orders the record as an argument rather than an inventory', async () => {
    const text = (await mountPanel(partner({
      redFlags: [ref_('f1', 'Financial Irregularity')],
      programAreaJudgements: [{ id: 'a1', name: 'Education', role: 'RecommendedFor' }],
      recommendationSummary: 'Strong in the south.',
    }))).text()

    // The order IS the editorial content: where the vetting reached, what was
    // raised, where we would work with them anyway, and why. It was carried by
    // four band LABELS while this was seven cards; at one card the zones carry
    // it, so the assertion moved from the labels to the fields themselves.
    const zones = ['Due diligence', 'Red flags', 'Recommended', 'Recommendation']
      .map((f) => text.indexOf(f))

    expect(zones.every((i) => i >= 0)).toBe(true)
    expect(zones).toEqual([...zones].sort((a, b) => a - b))
  })

  it('carries the judgements and the recommendation as part of the record', async () => {
    const text = (await mountPanel(partner({
      recommendationSummary: 'Strong distribution in the south.',
      programAreaJudgements: [{ id: 'a1', name: 'Education', role: 'RecommendedFor' }],
    }))).text()

    // They used to be left to `PartnerDecisionSummary` above the strip, which
    // took the step BETWEEN a raised concern and a granted decision off the
    // record — and left the tab's editor writing two fields it never showed.
    expect(text).toContain('Education')
    expect(text).toContain('Strong distribution in the south.')
  })

  it('renders a judgement role nobody filled, rather than omitting it', async () => {
    const text = (await mountPanel(partner({
      programAreaJudgements: [{ id: 'a1', name: 'Education', role: 'RecommendedFor' }],
    }))).text()

    // A role left empty is a field nobody filled, and on a record that is
    // information: without the empty rows a reader cannot tell an unjudged
    // partner from one judged safe everywhere. This is the whole reason these
    // render as labelled rows here and as chip clouds in the summary.
    expect(text).toContain('Use caution')
    expect(text).toContain('Avoid')
    expect(text).toContain('—')
  })

  it('states where the vetting stands without judging it', async () => {
    const wrapper = (await mountPanel(partner({
      dueDiligenceStatus: ref_('NotStarted', 'Not Started'),
    })))

    // Risk has a bad option and takes a tone; due diligence is a position in a
    // process, and `Not Started` is not a failing.
    expect(wrapper.text()).toContain('Not Started')
    expect(wrapper.text()).toContain('not a verdict')
  })

  it('leaves the address to Overview', async () => {
    const text = (await mountPanel(partner({
      address: {
        line1: '12 St Street',
        line2: null,
        city: 'Sanaa',
        state: null,
        postalCode: '123123',
        country: ref_('c1', 'Yemen'),
      },
    }))).text()

    expect(text).not.toContain('12 St Street')
  })

  it('names who acted and when, for the two facts somebody performed', async () => {
    const text = (await mountPanel(partner({
      approvedForNewProjects: true,
      approvedBy: { id: 'u1', name: 'Felipe A' },
      approvedOnUtc: '2026-03-12T00:00:00Z',
      approvalReason: 'Cleared after the March review.',
      mouSigned: true,
      mouSignedBy: { id: 'u2', name: 'Ana Silva' },
      mouSignedOnUtc: '2026-01-03T00:00:00Z',
    }))).text()

    expect(text).toContain('Approved for new projects')
    expect(text).toContain('Felipe A')
    expect(text).toContain('Cleared after the March review.')
    expect(text).toContain('Signed')
    expect(text).toContain('Ana Silva')
  })

  it('renders the author’s name, never the reference', async () => {
    // A `{ id, name }` dropped into a string reads "[object Object]" — which is
    // what the detail header's tooltip did against a real response before the
    // field was typed correctly.
    const text = (await mountPanel(partner({
      approvedForNewProjects: true,
      approvedBy: { id: 'u1', name: 'Felipe A' },
      approvedOnUtc: '2026-03-12T00:00:00Z',
    }))).text()

    expect(text).toContain('Felipe A')
    expect(text).not.toContain('object Object')
  })

  it('says a flagless partner was never flagged, and does not congratulate it', async () => {
    const wrapper = (await mountPanel(partner({ redFlags: [] })))

    // A flag is something somebody raises, so its absence is an act that did
    // not happen. It is NOT toned as good news — nobody decided this partner is
    // safe, they just never flagged it.
    expect(wrapper.text()).toContain('None raised')
    // Scoped to the row, not to "the first div containing the text". That
    // looser locator matched an ancestor wrapping the whole panel, so it only
    // passed while nothing else on the tab used the tone — and the judgement
    // rows legitimately do, on the "Recommended" label. Re-anchored again when
    // the bands collapsed into one card: there is no <section> to scope to now,
    // so it scopes to the definition list holding the red-flag row.
    const raised = wrapper.findAll('dl').find((d) => d.text().includes('None raised'))
    expect(raised?.html()).not.toContain('emerald')
  })

  it('states an absent decision instead of ending the card early', async () => {
    const text = (await mountPanel(partner({
      approvedForNewProjects: true,
      approvedBy: null,
      approvedOnUtc: null,
      approvalReason: null,
    }))).text()

    // The gate can be open with nobody having recorded opening it.
    expect(text).toContain('No decision recorded')
  })

  it('gives an unsigned MoU no signature line to miss', async () => {
    const text = (await mountPanel(partner({ mouSigned: false }))).text()

    expect(text).toContain('Not signed')
    expect(text).not.toContain('Signature not recorded')
  })

  it('drops an unset date rather than printing year one', async () => {
    const text = (await mountPanel(partner({
      approvedForNewProjects: true,
      approvedBy: { id: 'u1', name: 'Felipe A' },
      approvedOnUtc: '0001-01-01T00:00:00Z',
    }))).text()

    expect(text).toContain('Felipe A')
    expect(text).not.toContain('0001')
  })

  it('offers the whole record and no control to a reader', async () => {
    perms.value = ['srm:partners.read']

    const wrapper = (await mountPanel(partner({
      redFlags: [ref_('f1', 'Financial Irregularity')],
      programAreaJudgements: [{ id: 'a1', name: 'Education', role: 'RecommendedFor' }],
    })))

    // Not rendered, not disabled. A reader still gets the complete file.
    expect(wrapper.text()).toContain('Financial Irregularity')
    expect(wrapper.text()).toContain('Education')
    expect(wrapper.text()).not.toContain('Edit Compliance')
    expect(wrapper.find('[data-test="compliance-modal"]').exists()).toBe(false)
  })

  it('offers one edit control, on the card holding what it edits', async () => {
    const wrapper = (await mountPanel(partner()))

    // The endpoint is a single full replace of five fields, and they are all in
    // one card. The button sits on that card, so its scope is the box it is in
    // — which is what replaced the copy note explaining why it skipped approval
    // and the MoU.
    const controls = wrapper.findAll('button').filter((b) => b.text().includes('Edit Compliance'))
    expect(controls).toHaveLength(1)

    const record = wrapper.findAll('div').find((d) => d.text().includes('Edit Compliance'))
    expect(record?.text()).toContain('Due diligence')
    expect(record?.text()).toContain('Recommendation')
  })
})

describe('PartnerCompliancePanel open items', () => {
  const todo = async (p: PartnerDetail, key: 'approval' | 'mou') =>
    (await mountPanel(p)).find(`[data-todo="${key}"]`)

  it('marks nothing once the partner is approved and the MoU signed', async () => {
    const wrapper = await mountPanel(partner({ approvedForNewProjects: true, mouSigned: true }))

    expect(wrapper.find('[data-todo]').exists()).toBe(false)
  })

  it('tells a manager what approving unlocks', async () => {
    const el = await todo(partner({ mouSigned: true }), 'approval')

    expect(el.exists()).toBe(true)
    expect(el.text()).toContain('Approve this partner to make it available on new projects.')
  })

  it('warns the approver when the vetting behind the decision is unfinished', async () => {
    const el = await todo(partner({ dueDiligenceStatus: ref_('NotStarted', 'Not Started') }), 'approval')

    expect(el.text()).toContain('Due diligence is Not Started.')
  })

  it('does not mention due diligence once it is approved', async () => {
    const el = await todo(partner(), 'approval')

    expect(el.text()).not.toContain('Due diligence')
  })

  it('tells a manager the MoU is one-way and dated today', async () => {
    const el = await todo(partner({ approvedForNewProjects: true }), 'mou')

    expect(el.exists()).toBe(true)
    expect(el.text()).toContain('Mark it signed once the signed memorandum is in hand.')
    expect(el.text()).toContain("today's date")
  })

  it('lets the to-do stand in for "No decision recorded" on an unapproved partner', async () => {
    const text = (await mountPanel(partner())).text()

    expect(text).not.toContain('No decision recorded')
  })

  it('points a reader at who can act, instead of at a button they do not have', async () => {
    perms.value = ['srm:partners.read']
    const wrapper = await mountPanel(partner())

    expect(wrapper.find('[data-todo="approval"]').text()).toContain('A partner manager has to approve it')
    expect(wrapper.find('[data-todo="mou"]').text()).toContain('A partner manager records it')
  })
})

