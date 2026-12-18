import { describe, expect, it } from 'vitest'
import {
  allowedTransitions,
  transitionLabel,
  transitionMeta,
  isPausable,
} from '~~/layers/projects/constants/project-status'

describe('allowedTransitions', () => {
  it('offers the legal moves per origin', () => {
    expect(allowedTransitions('Draft')).toEqual(['Proposal', 'Cancelled'])
    expect(allowedTransitions('Proposal')).toEqual(['Planned', 'Rejected', 'Cancelled'])
    expect(allowedTransitions('Planned')).toEqual(['InProgress', 'Cancelled'])
    expect(allowedTransitions('InProgress')).toEqual(['Completed', 'Cancelled'])
  })

  it('offers nothing from a terminal status', () => {
    expect(allowedTransitions('Completed')).toEqual([])
    expect(allowedTransitions('Rejected')).toEqual([])
    expect(allowedTransitions('Cancelled')).toEqual([])
  })

  it('yields nothing for an unrecognised status', () => {
    expect(allowedTransitions('Whatever')).toEqual([])
  })

  it('drops the forward moves while paused but keeps Reject and Cancel', () => {
    // Approve blocked while paused; Reject/Cancel stay.
    expect(allowedTransitions('Proposal', true)).toEqual(['Rejected', 'Cancelled'])
    // Start blocked → only Cancel remains.
    expect(allowedTransitions('Planned', true)).toEqual(['Cancelled'])
    // Complete blocked → only Cancel remains.
    expect(allowedTransitions('InProgress', true)).toEqual(['Cancelled'])
  })
})

describe('transitionLabel', () => {
  it('keys the verb off the target', () => {
    expect(transitionLabel('Proposal')).toBe('Submit')
    expect(transitionLabel('Planned')).toBe('Approve')
    expect(transitionLabel('InProgress')).toBe('Start')
    expect(transitionLabel('Completed')).toBe('Complete')
    expect(transitionLabel('Rejected')).toBe('Reject')
    expect(transitionLabel('Cancelled')).toBe('Cancel')
  })
})

describe('transitionMeta reason requirement', () => {
  it('requires a reason only for Reject, optional for Cancel, none otherwise', () => {
    expect(transitionMeta('Rejected').reason).toBe('required')
    expect(transitionMeta('Cancelled').reason).toBe('optional')
    expect(transitionMeta('Planned').reason).toBe('none')
    expect(transitionMeta('InProgress').reason).toBe('none')
    expect(transitionMeta('Completed').reason).toBe('none')
    expect(transitionMeta('Proposal').reason).toBe('none')
  })
})

describe('isPausable', () => {
  it('is true only within the running band', () => {
    expect(isPausable('Proposal')).toBe(true)
    expect(isPausable('Planned')).toBe(true)
    expect(isPausable('InProgress')).toBe(true)
    expect(isPausable('Draft')).toBe(false)
    expect(isPausable('Completed')).toBe(false)
    expect(isPausable('Rejected')).toBe(false)
    expect(isPausable('Cancelled')).toBe(false)
  })
})
