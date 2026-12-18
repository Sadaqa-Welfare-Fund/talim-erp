import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import PartnerOnboardingMini from '~~/layers/partners/components/PartnerOnboardingMini.vue'

const ref_ = (id: string, name: string) => ({ id, name, code: null })

function row(overrides: Record<string, unknown> = {}) {
  return {
    status: ref_('Draft', 'Draft'),
    dueDiligenceStatus: ref_('NotStarted', 'Not Started'),
    mouSigned: false,
    approvedForNewProjects: false,
    ...overrides,
  }
}

function mountMini(overrides: Record<string, unknown> = {}) {
  return mount(PartnerOnboardingMini, { props: { partner: row(overrides) as never } })
}

describe('PartnerOnboardingMini', () => {
  it('captions the waiting step and counts what is done', () => {
    const w = mountMini({ dueDiligenceStatus: ref_('Approved', 'Approved') })

    expect(w.text()).toContain('MoU signed')
    expect(w.text()).toContain('2/4')
    expect(w.attributes('role')).toBe('img')
    expect(w.attributes('aria-label')).toBe('Onboarding 2/4, MoU signed')
  })

  it('draws one square per step, in its state', () => {
    const w = mountMini({ dueDiligenceStatus: ref_('Approved', 'Approved') })

    expect(w.findAll('[data-node]').map((n) => n.attributes('data-node')))
      .toEqual(['done', 'done', 'current', 'upcoming'])
  })

  it('names each square for a hover', () => {
    const w = mountMini()

    expect(w.findAll('[data-node]').map((n) => n.attributes('title')))
      .toEqual(['Profile — done', 'Due diligence — current', 'MoU signed', 'Approved for projects'])
  })

  it.each([
    [{}, 'progress'],
    [{ dueDiligenceStatus: ref_('Rejected', 'Rejected') }, 'blocked'],
    [{ status: ref_('Suspended', 'Suspended') }, 'suspended'],
  ])('carries the journey state for styling (%o)', (overrides, state) => {
    expect(mountMini(overrides).attributes('data-journey')).toBe(state)
  })
})
