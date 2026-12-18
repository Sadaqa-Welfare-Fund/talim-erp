/**
 * PartnerStatusStrip — heads the partner rail. Its words come from
 * `deriveStatusStrip` (tested on its own); here only that it renders them, in
 * the strip's tone, with the subline only when there is one.
 */
import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'

import PartnerStatusStrip from '~~/layers/partners/components/PartnerStatusStrip.vue'
import { partnerDetail, ref_ } from './fixtures/partner-detail'
import type { PartnerDetail } from '~~/layers/partners/types/partner'

const mountStrip = (p: PartnerDetail) => mount(PartnerStatusStrip, { props: { partner: p } })

describe('PartnerStatusStrip', () => {
  it('reads as an active partner once onboarded, in the success tone, with no subline', () => {
    const w = mountStrip(partnerDetail())

    expect(w.text()).toBe('Active partner')
    expect(w.attributes('data-tone')).toBe('success')
    expect(w.find('[data-test="strip-sub"]').exists()).toBe(false)
  })

  it('names the count and the next step for a prospect', () => {
    const w = mountStrip(partnerDetail({
      status: ref_('Draft', 'Draft'),
      dueDiligenceStatus: ref_('NotStarted', 'Not Started'),
      mouSigned: false,
      approvedForNewProjects: false,
    }))

    expect(w.text()).toContain('Potential partner — 1 of 4 steps complete')
    expect(w.find('[data-test="strip-sub"]').text()).toBe('Next: Due diligence · Can’t be used in new projects yet')
    expect(w.attributes('data-tone')).toBe('warn')
  })

  it('carries the suspended banner in the strip slot', () => {
    const w = mountStrip(partnerDetail({ status: ref_('Suspended', 'Suspended') }))

    expect(w.text()).toBe('This partner is suspended, paused until reactivated')
    expect(w.text()).not.toContain('steps complete')
  })

  it('carries the archived banner in a neutral tone', () => {
    const w = mountStrip(partnerDetail({ status: ref_('Archived', 'Archived') }))

    expect(w.text()).toBe('This partner is archived')
    expect(w.attributes('data-tone')).toBe('neutral')
  })
})
