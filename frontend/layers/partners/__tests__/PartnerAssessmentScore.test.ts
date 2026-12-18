/**
 * PartnerAssessmentScore — the rail's assessment readout, ported from the old
 * header: the figure with its ceiling, toned; "No ratings yet" when null.
 */
import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'

import PartnerAssessmentScore from '~~/layers/partners/components/PartnerAssessmentScore.vue'

const mountScore = (score: number | null) => mount(PartnerAssessmentScore, { props: { score } })

describe('PartnerAssessmentScore', () => {
  it('shows the figure with the ceiling it is measured against', () => {
    const text = mountScore(3.83).text()

    expect(text).toContain('Assessment')
    expect(text).toContain('3.83')
    expect(text).toContain('/ 5')
  })

  it('reads the whole statement to a screen reader, not just the numeral', () => {
    expect(mountScore(4).attributes('aria-label')).toBe('Assessment score: 4.00 out of 5')
  })

  it('says an unassessed partner has no ratings, with no stand-in number', () => {
    const w = mountScore(null)

    expect(w.text()).toContain('No ratings yet')
    expect(w.text()).not.toContain('0.00')
    expect(w.text()).not.toContain('/ 5')
    expect(w.attributes('aria-label')).toBe('Assessment score: not assessed')
  })
})
