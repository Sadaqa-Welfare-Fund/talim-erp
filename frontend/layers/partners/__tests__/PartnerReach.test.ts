/**
 * PartnerReach — how to reach the partner: email, phone and website as links
 * that open what they name, each with a copy button. Ported from the old header.
 */
import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'

import PartnerReach from '~~/layers/partners/components/PartnerReach.vue'
import { partnerDetail } from './fixtures/partner-detail'
import type { PartnerDetail } from '~~/layers/partners/types/partner'

const reach = { email: 'ops@crescent.org', phone: '+254 700 000 000', website: 'crescent.org' }

const mountReach = (p: PartnerDetail) =>
  mount(PartnerReach, {
    props: { partner: p },
    global: { stubs: { AppCopyButton: { props: ['value', 'label'], template: '<button :data-copy="label" :data-value="value" />' } } },
  })

describe('PartnerReach', () => {
  it('heads the block "Reach"', () => {
    expect(mountReach(partnerDetail(reach)).text()).toContain('Reach')
  })

  it('opens the mail client from the email', () => {
    const a = mountReach(partnerDetail(reach)).find('a[href^="mailto:"]')

    expect(a.attributes('href')).toBe('mailto:ops@crescent.org')
    expect(a.text()).toBe('ops@crescent.org')
  })

  it('dials the phone, without the spaces it is written with', () => {
    const a = mountReach(partnerDetail(reach)).find('a[href^="tel:"]')

    expect(a.attributes('href')).toBe('tel:+254700000000')
    expect(a.text()).toBe('+254 700 000 000')
  })

  it('opens a bare website over https in a new tab', () => {
    const a = mountReach(partnerDetail(reach)).find('a[target="_blank"]')

    expect(a.attributes('href')).toBe('https://crescent.org')
    expect(a.attributes('rel')).toContain('noopener')
    expect(a.text()).toBe('crescent.org')
  })

  it('keeps a website that already names its scheme', () => {
    const a = mountReach(partnerDetail({ ...reach, website: 'http://crescent.org/about' })).find('a[target="_blank"]')

    expect(a.attributes('href')).toBe('http://crescent.org/about')
  })

  it('offers a copy of each fact on file', () => {
    const w = mountReach(partnerDetail(reach))

    expect(w.find('[data-copy="email"]').attributes('data-value')).toBe('ops@crescent.org')
    expect(w.find('[data-copy="phone"]').attributes('data-value')).toBe('+254 700 000 000')
    expect(w.find('[data-copy="website"]').attributes('data-value')).toBe('crescent.org')
  })

  it('links and copies nothing that is not on file', () => {
    const w = mountReach(partnerDetail({ email: null, phone: null, website: null }))

    expect(w.findAll('a')).toHaveLength(0)
    expect(w.findAll('[data-copy]')).toHaveLength(0)
    expect(w.text()).toContain('No website')
  })
})
