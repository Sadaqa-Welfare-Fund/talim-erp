/**
 * PartnerIdentity — who the partner is: avatar letter, the name as the page's
 * h1, "City · Country · Type", and the status, risk and approval chips. Ported
 * from the old PartnerDetailHeader's identity block.
 */
import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'

import PartnerIdentity from '~~/layers/partners/components/PartnerIdentity.vue'
import { partnerDetail, ref_ } from './fixtures/partner-detail'
import type { PartnerDetail } from '~~/layers/partners/types/partner'

const mountIdentity = (p: PartnerDetail, compact = false) =>
  mount(PartnerIdentity, {
    props: { partner: p, compact },
    global: { stubs: { AppStatusChip: { props: ['label', 'tone'], template: '<span data-chip :data-tone="tone">{{ label }}</span>' } } },
  })

const kabul = {
  line1: '1 Main St',
  line2: null,
  city: ref_('c-kabul', 'Kabul'),
  state: null,
  postalCode: null,
  country: ref_('co-af', 'Afghanistan'),
}

describe('PartnerIdentity', () => {
  it('names the partner as the page heading, with its initial as the avatar', () => {
    const w = mountIdentity(partnerDetail({ name: 'AI Foundation' }))

    expect(w.find('h1').text()).toBe('AI Foundation')
    expect(w.find('[data-test="partner-avatar"]').text()).toBe('A')
  })

  it('reads city, countries and type on one line', () => {
    const w = mountIdentity(partnerDetail({
      address: kabul as never,
      countries: [ref_('co-af', 'Afghanistan')],
      partnerType: ref_('t-ngo', 'NGO'),
    }))

    expect(w.find('[data-test="partner-location"]').text()).toBe('Kabul · Afghanistan · NGO')
  })

  it('names the city, never its reference', () => {
    const w = mountIdentity(partnerDetail({ address: kabul as never }))

    expect(w.text()).not.toContain('[object Object]')
  })

  it('carries the status, risk and approval chips', () => {
    const chips = mountIdentity(partnerDetail()).findAll('[data-chip]').map((c) => c.text())

    expect(chips).toEqual(['Active', 'Low risk', 'Approved for new projects'])
  })

  it('says a partner is not approved', () => {
    expect(mountIdentity(partnerDetail({ approvedForNewProjects: false })).text()).toContain('Not approved')
  })

  it('labels an unassessed partner\'s risk chip without the "risk" suffix', () => {
    const text = mountIdentity(partnerDetail({ riskLevel: ref_('Unassessed', 'Not assessed'), assessmentScore: null })).text()

    expect(text).toContain('Not assessed')
    expect(text).not.toContain('Not assessed risk')
  })

  it('suffixes a rated partner\'s risk chip', () => {
    expect(mountIdentity(partnerDetail({ riskLevel: ref_('High', 'High') })).text()).toContain('High risk')
  })

  it('puts who approved, when and why on the approval chip\'s tooltip, by name', () => {
    const w = mountIdentity(partnerDetail({
      approvedBy: { id: 'u1', name: 'Maria Santos' },
      approvedOnUtc: '2026-11-08T10:00:00Z',
      approvalReason: 'Clean audit',
    }))
    const tip = w.findComponent({ name: 'UTooltip' }).props('text') as string

    expect(tip).toMatch(/^by Maria Santos · .+\nClean audit$/)
    expect(tip).not.toContain('[object Object]')
  })

  it('attaches no tooltip text when no provenance was recorded', () => {
    expect(mountIdentity(partnerDetail()).findComponent({ name: 'UTooltip' }).props('text')).toBeUndefined()
  })

  it.each(['Suspended', 'Archived'])('desaturates the avatar for a %s partner', (id) => {
    const cls = mountIdentity(partnerDetail({ status: ref_(id, id) })).find('[data-test="partner-avatar"]').classes()

    expect(cls).toContain('bg-surface-200')
  })

  it('sizes down on a phone (compact), as the project identity does', () => {
    const full = mountIdentity(partnerDetail())
    const compact = mountIdentity(partnerDetail(), true)

    expect(full.find('[data-test="partner-avatar"]').classes()).toContain('size-14')
    expect(compact.find('[data-test="partner-avatar"]').classes()).toContain('size-12')
    expect(compact.find('[data-test="partner-avatar"]').classes()).not.toContain('size-14')
    expect(full.find('h1').classes()).toContain('text-xl')
    expect(compact.find('h1').classes()).toContain('text-lg')
  })
})
