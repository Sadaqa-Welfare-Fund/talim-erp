import { describe, expect, it } from 'vitest'
import { allowedTransitions, transitionLabel, transitionMeta } from '~~/layers/campaigns/constants/campaign-status'

describe('campaign-status transitions', () => {
  it('offers the legal targets per state, never Draft', () => {
    expect(allowedTransitions('Draft')).toEqual(['Planned', 'Active', 'Archived'])
    expect(allowedTransitions('Planned')).toEqual(['Active', 'Archived'])
    expect(allowedTransitions('Active')).toEqual(['Completed', 'Archived'])
    expect(allowedTransitions('Completed')).toEqual(['Active', 'Archived'])
    expect(allowedTransitions('Archived')).toEqual(['Active'])
    // No state ever targets Draft.
    for (const targets of Object.values({ Draft: allowedTransitions('Draft') }))
      expect(targets).not.toContain('Draft')
  })

  it('unknown status yields no transitions', () => {
    expect(allowedTransitions('Nonsense')).toEqual([])
  })

  it('labels → Active by origin: Activate / Reopen / Restore', () => {
    expect(transitionLabel('Draft', 'Active')).toBe('Activate')
    expect(transitionLabel('Planned', 'Active')).toBe('Activate')
    expect(transitionLabel('Completed', 'Active')).toBe('Reopen')
    expect(transitionLabel('Archived', 'Active')).toBe('Restore')
  })

  it('labels the other targets', () => {
    expect(transitionLabel('Draft', 'Planned')).toBe('Plan')
    expect(transitionLabel('Active', 'Completed')).toBe('Complete')
    expect(transitionLabel('Active', 'Archived')).toBe('Archive')
  })

  // The phone's status sheet says what each move does, not only its verb.
  it('says what each move does', () => {
    expect(transitionMeta('Draft', 'Planned').hint).toBe('Dates and projects are set; not running yet')
    expect(transitionMeta('Draft', 'Active').hint).toBe('Starts the campaign now')
    expect(transitionMeta('Active', 'Completed').hint).toBe('Closes the run. You can reopen it later.')
    expect(transitionMeta('Completed', 'Active').hint).toBe('Runs the campaign again')
    expect(transitionMeta('Archived', 'Active').hint).toBe('Brings it back to the list, running')
    expect(transitionMeta('Draft', 'Archived').hint).toBe('Hides it from the list. You can restore it later.')
  })
})
