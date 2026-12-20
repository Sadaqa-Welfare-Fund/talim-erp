import { describe, expect, it } from 'vitest'
import {
  PARTNER_TRANSITIONS,
  allowedTransitions,
  transitionLabel,
  riskTone,
  transitionMeta,
} from '~~/layers/partners/constants/partner-status'
import type { PartnerStatusCode } from '~~/layers/partners/types/partner'

const ALL: PartnerStatusCode[] = ['Draft', 'Active', 'Suspended', 'Archived']

describe('allowedTransitions', () => {
  it('offers activate and archive from Draft', () => {
    expect(allowedTransitions('Draft')).toEqual(['Active', 'Archived'])
  })

  it('offers suspend and archive from Active', () => {
    expect(allowedTransitions('Active')).toEqual(['Suspended', 'Archived'])
  })

  it('offers activate and archive from Suspended', () => {
    expect(allowedTransitions('Suspended')).toEqual(['Active', 'Archived'])
  })

  it('exits Archived only to Active', () => {
    expect(allowedTransitions('Archived')).toEqual(['Active'])
  })

  it('returns an empty list for an unknown status', () => {
    expect(allowedTransitions('Retired' as PartnerStatusCode)).toEqual([])
  })
})

describe('transition invariants', () => {
  it('never offers Draft as a target', () => {
    for (const from of ALL) {
      expect(allowedTransitions(from)).not.toContain('Draft')
    }
  })

  it('never offers the current status as a target', () => {
    for (const from of ALL) {
      expect(allowedTransitions(from)).not.toContain(from)
    }
  })

  it('covers every status in the table', () => {
    expect(Object.keys(PARTNER_TRANSITIONS).sort()).toEqual([...ALL].sort())
  })
})

describe('allowedTransitions — the full 4×4 matrix', () => {
  // Rows are the origin, columns Draft/Active/Suspended/Archived.
  const matrix: Record<PartnerStatusCode, Record<PartnerStatusCode, boolean>> = {
    Draft: { Draft: false, Active: true, Suspended: false, Archived: true },
    Active: { Draft: false, Active: false, Suspended: true, Archived: true },
    Suspended: { Draft: false, Active: true, Suspended: false, Archived: true },
    Archived: { Draft: false, Active: true, Suspended: false, Archived: false },
  }

  for (const from of ALL) {
    for (const to of ALL) {
      const expected = matrix[from][to]
      it(`${from} → ${to} is ${expected ? 'legal' : 'illegal'}`, () => {
        expect(allowedTransitions(from).includes(to)).toBe(expected)
      })
    }
  }
})

describe('transitionLabel', () => {
  it('reads "Restore" leaving Archived, not "Activate"', () => {
    expect(transitionLabel('Archived', 'Active')).toBe('Restore')
  })

  it('reads "Activate" from Draft and Suspended', () => {
    expect(transitionLabel('Draft', 'Active')).toBe('Activate')
    expect(transitionLabel('Suspended', 'Active')).toBe('Activate')
  })

  it('labels the remaining targets by their verb', () => {
    expect(transitionLabel('Active', 'Suspended')).toBe('Suspend')
    expect(transitionLabel('Active', 'Archived')).toBe('Archive')
  })
})

describe('transitionMeta', () => {
  it('confirms only the transitions that restrict the partner', () => {
    expect(transitionMeta('Active', 'Suspended').confirm).not.toBeNull()
    expect(transitionMeta('Active', 'Archived').confirm).not.toBeNull()
    expect(transitionMeta('Draft', 'Active').confirm).toBeNull()
    expect(transitionMeta('Archived', 'Active').confirm).toBeNull()
  })

  it('names the partner in the confirmation header', () => {
    expect(transitionMeta('Active', 'Archived').confirm?.header('Bangladesh Foundation')).toBe(
      'Archive Bangladesh Foundation?',
    )
  })

  it('states that the change can be undone', () => {
    expect(transitionMeta('Active', 'Archived').confirm?.message).toContain('restore')
    expect(transitionMeta('Active', 'Suspended').confirm?.message).toContain('activate')
  })

  it('keeps the success message on the same verb as the label', () => {
    expect(transitionMeta('Active', 'Archived').success).toBe('Partner archived')
    expect(transitionMeta('Archived', 'Active').success).toBe('Partner restored')
    expect(transitionMeta('Draft', 'Active').success).toBe('Partner activated')
    expect(transitionMeta('Active', 'Suspended').success).toBe('Partner suspended')
  })

  it('distinguishes restore from activate visually', () => {
    expect(transitionMeta('Archived', 'Active').icon).not.toBe(transitionMeta('Draft', 'Active').icon)
  })
})

describe('riskTone', () => {
  it('renders Unassessed as neutral, not as a degree of risk', () => {
    // An absence of assessment is colourless. Anything else reads as a mild
    // version of Low, which is the false negative the derived level removed.
    expect(riskTone('Unassessed')).toBe('neutral')
  })

  it('still colours the four real bands', () => {
    expect(riskTone('Low')).toBe('success')
    expect(riskTone('Medium')).toBe('warn')
    expect(riskTone('High')).toBe('danger')
    expect(riskTone('Critical')).toBe('danger')
  })
})
