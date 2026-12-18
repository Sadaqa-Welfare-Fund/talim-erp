import { describe, expect, it } from 'vitest'
import { deriveJourney, deriveOnboarding, deriveStatusStrip } from '~~/layers/partners/constants/partner-onboarding'
import { isUsableForNewProjects } from '~~/layers/partners/constants/partner-status'
import type { PartnerDetail } from '~~/layers/partners/types/partner'

const ref_ = (id: string, name: string) => ({ id, name, code: null })
const fmt = (iso: string) => `D(${iso.slice(0, 10)})`

function partner(overrides: Record<string, unknown> = {}): PartnerDetail {
  return {
    id: 'p1',
    name: 'Crescent Relief Foundation',
    status: ref_('Draft', 'Draft'),
    dueDiligenceStatus: ref_('NotStarted', 'Not Started'),
    mouSigned: false,
    mouSignedOnUtc: null,
    mouSignedBy: null,
    approvedForNewProjects: false,
    approvedOnUtc: null,
    approvedBy: null,
    createdOnUtc: '2026-11-01T10:00:00Z',
    ...overrides,
  } as unknown as PartnerDetail
}

const onboarded = () => partner({
  status: ref_('Active', 'Active'),
  dueDiligenceStatus: ref_('Approved', 'Approved'),
  mouSigned: true,
  approvedForNewProjects: true,
})

describe('isUsableForNewProjects', () => {
  it('needs both Active and approved', () => {
    expect(isUsableForNewProjects(onboarded())).toBe(true)
    expect(isUsableForNewProjects(partner({ approvedForNewProjects: true }))).toBe(false)
    expect(isUsableForNewProjects(partner({ status: ref_('Active', 'Active') }))).toBe(false)
  })
})

describe('deriveOnboarding', () => {
  it('lists the four steps in order, approval last', () => {
    // No Active step: approving a Draft partner activates it in the same act,
    // so activation is not a step anyone takes on its own.
    expect(deriveOnboarding(partner(), fmt).steps.map((s) => s.key))
      .toEqual(['profile', 'dueDiligence', 'mou', 'approval'])
  })

  it('counts only the profile for a fresh Draft partner and makes due diligence current', () => {
    const o = deriveOnboarding(partner(), fmt)

    expect(o.doneCount).toBe(1)
    expect(o.total).toBe(4)
    expect(o.current?.key).toBe('dueDiligence')
    expect(o.complete).toBe(false)
    expect(o.steps.map((s) => s.state)).toEqual(['done', 'current', 'upcoming', 'upcoming'])
  })

  it('labels the current due diligence step with its own status', () => {
    const o = deriveOnboarding(partner({ dueDiligenceStatus: ref_('InProgress', 'In Progress') }), fmt)

    expect(o.current?.statusLabel).toBe('In Progress')
    expect(o.current?.tone).toBe('warn')
  })

  it('labels steps Done, Now and Pending, with the vetting line on an undecided due diligence', () => {
    const o = deriveOnboarding(partner(), fmt)

    expect(o.steps.map((s) => s.statusLabel)).toEqual(['Done', 'Now', 'Pending', 'Pending'])
    expect(o.steps.map((s) => s.tone)).toEqual(['success', 'warn', 'neutral', 'neutral'])
    expect(o.current?.meta).toBe('Vetting legitimacy, governance and finances')
    expect(o.steps[2]?.meta).toBeNull()
  })

  it('labels a current step other than due diligence Now', () => {
    const o = deriveOnboarding(partner({ dueDiligenceStatus: ref_('Approved', 'Approved') }), fmt)

    expect(o.current?.key).toBe('mou')
    expect(o.current?.statusLabel).toBe('Now')
    expect(o.current?.tone).toBe('warn')
  })

  it('names who created the profile when the wire carries it', () => {
    const o = deriveOnboarding(partner({ createdBy: { id: 'u1', name: 'Amina Yusuf' } }), fmt)

    expect(o.steps[0]?.meta).toBe('Created · D(2026-11-01) · Amina Yusuf')
  })

  it('stamps a decided due diligence with its status, date and author', () => {
    const stamp = { dueDiligenceChangedOnUtc: '2026-11-05T09:00:00Z', dueDiligenceChangedBy: { id: 'u2', name: 'Felipe A' } }
    const meta = (id: string, name: string) =>
      deriveOnboarding(partner({ dueDiligenceStatus: ref_(id, name), ...stamp }), fmt).steps[1]?.meta

    expect(meta('Approved', 'Approved')).toBe('Approved · D(2026-11-05) · Felipe A')
    expect(meta('InProgress', 'In Progress')).toBe('In Progress · D(2026-11-05) · Felipe A')
    expect(meta('Rejected', 'Rejected')).toBe('Rejected · D(2026-11-05) · Felipe A')
  })

  it('shows the due diligence status alone when nobody stamped it', () => {
    const meta = (id: string, name: string) =>
      deriveOnboarding(partner({ dueDiligenceStatus: ref_(id, name) }), fmt).steps[1]?.meta

    expect(meta('Approved', 'Approved')).toBe('Approved')
    expect(meta('Rejected', 'Rejected')).toBe('Rejected')
  })

  it('marks a rejected due diligence as danger', () => {
    const o = deriveOnboarding(partner({ dueDiligenceStatus: ref_('Rejected', 'Rejected') }), fmt)

    expect(o.current?.key).toBe('dueDiligence')
    expect(o.current?.statusLabel).toBe('Rejected')
    expect(o.current?.tone).toBe('danger')
  })

  it('judges each step on its own predicate, so a later step can be done first', () => {
    const o = deriveOnboarding(partner({
      dueDiligenceStatus: ref_('Approved', 'Approved'),
      approvedForNewProjects: true,
    }), fmt)

    expect(o.current?.key).toBe('mou')
    expect(o.steps.find((s) => s.key === 'approval')?.state).toBe('done')
    expect(o.doneCount).toBe(3)
  })

  it('carries provenance where the partner holds it', () => {
    const o = deriveOnboarding(onboarded(), fmt)
    const meta = (k: string) => o.steps.find((s) => s.key === k)?.meta
    const withProvenance = deriveOnboarding(partner({
      mouSigned: true,
      mouSignedOnUtc: '2026-11-08T00:00:00Z',
      mouSignedBy: { id: 'u1', name: 'Maria Santos' },
      approvedForNewProjects: true,
      approvedOnUtc: '2026-11-09T00:00:00Z',
      approvedBy: { id: 'u2', name: 'Felipe Assis' },
    }), fmt)
    const meta2 = (k: string) => withProvenance.steps.find((s) => s.key === k)?.meta

    expect(meta('profile')).toBe('Created · D(2026-11-01)')
    expect(meta2('mou')).toBe('Signed · D(2026-11-08) · Maria Santos')
    expect(meta2('approval')).toBe('Approved · D(2026-11-09) · Felipe Assis')
    // Signed with no stamp on the wire: the fact alone, never a blank date.
    expect(meta('mou')).toBe('Signed')
  })

  it('drops an unset created date', () => {
    const o = deriveOnboarding(partner({ createdOnUtc: '0001-01-01T00:00:00Z' }), fmt)

    expect(o.steps[0]?.meta).toBeNull()
  })

  it('is complete when every step is done', () => {
    const o = deriveOnboarding(onboarded(), fmt)

    expect(o.complete).toBe(true)
    expect(o.current).toBeNull()
    expect(o.doneCount).toBe(4)
    expect(o.usable).toBe(true)
  })

  it('flags a suspended or archived partner as dormant', () => {
    for (const s of ['Suspended', 'Archived']) {
      const o = deriveOnboarding(partner({ status: ref_(s, s) }), fmt)

      expect(o.dormant).toBe(true)
    }
    expect(deriveOnboarding(partner(), fmt).dormant).toBe(false)
  })
})

describe('deriveJourney', () => {
  // A list row carries only the four step predicates, no provenance.
  const row = (overrides: Record<string, unknown> = {}) => ({
    status: ref_('Draft', 'Draft'),
    dueDiligenceStatus: ref_('NotStarted', 'Not Started'),
    mouSigned: false,
    approvedForNewProjects: false,
    ...overrides,
  }) as Parameters<typeof deriveJourney>[0]

  it('names the step a fresh draft waits on', () => {
    const j = deriveJourney(row())

    expect(j.state).toBe('progress')
    expect(j.caption).toBe('Due diligence')
    expect(j.doneCount).toBe(1)
    expect(j.total).toBe(4)
    expect(j.nodes.map((n) => n.state)).toEqual(['done', 'current', 'upcoming', 'upcoming'])
  })

  it('judges each step on its own, so a later step can be done while an earlier one is open', () => {
    const j = deriveJourney(row({ approvedForNewProjects: true }))

    expect(j.caption).toBe('Due diligence')
    expect(j.doneCount).toBe(2)
    expect(j.nodes.map((n) => n.state)).toEqual(['done', 'current', 'upcoming', 'done'])
  })

  it('reads Active once every step is done', () => {
    const j = deriveJourney(row({
      status: ref_('Active', 'Active'),
      dueDiligenceStatus: ref_('Approved', 'Approved'),
      mouSigned: true,
      approvedForNewProjects: true,
    }))

    expect(j.state).toBe('complete')
    expect(j.caption).toBe('Active')
    expect(j.doneCount).toBe(4)
  })

  it('marks a rejected due diligence as blocked', () => {
    const j = deriveJourney(row({ dueDiligenceStatus: ref_('Rejected', 'Rejected') }))

    expect(j.state).toBe('blocked')
    expect(j.caption).toBe('Due diligence rejected')
    expect(j.nodes[1]!.state).toBe('current')
  })

  it.each([
    ['Suspended', 'suspended'],
    ['Archived', 'archived'],
  ] as const)('lets a %s status speak for the partner', (id, state) => {
    const j = deriveJourney(row({
      status: ref_(id, id),
      dueDiligenceStatus: ref_('Rejected', 'Rejected'),
      mouSigned: true,
    }))

    expect(j.state).toBe(state)
    expect(j.caption).toBe(id)
    expect(j.doneCount).toBe(2)
  })
})

describe('deriveStatusStrip', () => {
  it('reads as an active partner once every step is done, with no subline', () => {
    const s = deriveStatusStrip(onboarded())

    expect(s.title).toBe('Active partner')
    expect(s.sub).toBeNull()
    expect(s.tone).toBe('success')
  })

  it('counts the steps done, names the next one and the cost, for a prospect', () => {
    const s = deriveStatusStrip(partner({ dueDiligenceStatus: ref_('Approved', 'Approved') }))

    expect(s.title).toBe('Potential partner — 2 of 4 steps complete')
    expect(s.sub).toBe('Next: MoU signed · Can’t be used in new projects yet')
    expect(s.tone).toBe('warn')
  })

  it('starts a fresh draft at one step complete, next due diligence', () => {
    const s = deriveStatusStrip(partner())

    expect(s.title).toBe('Potential partner — 1 of 4 steps complete')
    expect(s.sub).toBe('Next: Due diligence · Can’t be used in new projects yet')
  })

  it('says a usable partner with open steps is usable, not a prospect', () => {
    const s = deriveStatusStrip({ ...onboarded(), dueDiligenceStatus: ref_('InProgress', 'In Progress') })

    expect(s.title).toBe('Onboarding incomplete — 3 of 4 steps complete')
    expect(s.sub).toBe('Next: Due diligence · Usable in new projects')
    expect(s.tone).toBe('warn')
  })

  it('keeps the suspended banner, whatever the onboarding', () => {
    const s = deriveStatusStrip(partner({ status: ref_('Suspended', 'Suspended') }))

    expect(s.title).toBe('This partner is suspended, paused until reactivated')
    expect(s.sub).toBeNull()
    expect(s.tone).toBe('warn')
  })

  it('keeps the archived banner, in a neutral tone', () => {
    const s = deriveStatusStrip({ ...onboarded(), status: ref_('Archived', 'Archived') })

    expect(s.title).toBe('This partner is archived')
    expect(s.sub).toBeNull()
    expect(s.tone).toBe('neutral')
  })
})
