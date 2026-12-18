import { describe, expect, it } from 'vitest'
import {
  ACTIVITY_TONE_CLASSES,
  activityMarker,
} from '~~/layers/shared/constants/activity-markers'

// The actions the backend emits today, from the two features that write them.
const KNOWN = [
  'Created',
  'Activated',
  'Restored',
  'Suspended',
  'Archived',
  'Approved',
  'ApprovalRevoked',
]

describe('activityMarker', () => {
  it('gives every known action an icon and a tone', () => {
    for (const action of KNOWN) {
      const marker = activityMarker(action)
      expect(marker.icon).toMatch(/^i-(lucide|tabler)-/)
      expect(ACTIVITY_TONE_CLASSES[marker.tone]).toBeTruthy()
    }
  })

  it('marks a revocation as destructive', () => {
    expect(activityMarker('ApprovalRevoked').tone).toBe('danger')
  })

  it('marks a suspension as a warning', () => {
    expect(activityMarker('Suspended').tone).toBe('warn')
  })

  it('distinguishes restore from activate', () => {
    expect(activityMarker('Restored').icon).not.toBe(activityMarker('Activated').icon)
  })

  it('falls back to a neutral marker for an action it has never seen', () => {
    // The property that matters: a new backend action must still render.
    //
    // The fixture is FABRICATED, and deliberately so. This used to name a real
    // action the table had not mapped yet — `MouSigned` — which made the test
    // fail the day somebody gave that action an icon, reporting a regression
    // where there was an improvement. A code no backend will ever emit cannot be
    // mapped out from under it.
    const marker = activityMarker('SomethingTheBackendHasNotInvented')
    expect(marker.tone).toBe('neutral')
    expect(marker.icon).toMatch(/^i-(lucide|tabler)-/)
  })

  it('never returns an undefined marker', () => {
    expect(activityMarker('')).toBeDefined()
    expect(activityMarker('SomethingEntirelyNew')).toBeDefined()
  })
})
