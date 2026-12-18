import { describe, expect, it } from 'vitest'
import {
  statusTone,
  priorityTone,
  isMutedStatus,
  MUTED_TASK_STATUSES,
  ALL_TASK_STATUSES_OPTION,
} from '~~/layers/tasks/constants/task-status'

describe('statusTone', () => {
  it('maps each lifecycle status to its tone', () => {
    expect(statusTone('Pending')).toBe('neutral')
    expect(statusTone('InProgress')).toBe('primary')
    expect(statusTone('Completed')).toBe('success')
    expect(statusTone('Cancelled')).toBe('danger')
  })

  it('falls back to neutral for an unknown, null, or absent value', () => {
    // A status the backend adds later renders as a plain chip rather than an
    // unstyled one — the label still comes from the catalogue, so it reads fine.
    expect(statusTone('Archived')).toBe('neutral')
    expect(statusTone(null)).toBe('neutral')
    expect(statusTone(undefined)).toBe('neutral')
    expect(statusTone('')).toBe('neutral')
  })
})

describe('priorityTone', () => {
  it('escalates tone with priority', () => {
    expect(priorityTone('Low')).toBe('neutral')
    expect(priorityTone('Medium')).toBe('info')
    expect(priorityTone('High')).toBe('warn')
    expect(priorityTone('Urgent')).toBe('danger')
  })

  it('falls back to neutral for an unknown, null, or absent value', () => {
    expect(priorityTone('Critical')).toBe('neutral')
    expect(priorityTone(null)).toBe('neutral')
    expect(priorityTone(undefined)).toBe('neutral')
  })
})

describe('isMutedStatus', () => {
  it('mutes cancelled work', () => {
    expect(isMutedStatus('Cancelled')).toBe(true)
  })

  it('does NOT mute completed work', () => {
    // Muting marks ABANDONED work. A completed task is finished work, and
    // dimming it would say something untrue — the same line the projects muted
    // set draws by covering Cancelled/Rejected and leaving Completed alone.
    expect(isMutedStatus('Completed')).toBe(false)
  })

  it('does not mute live statuses', () => {
    expect(isMutedStatus('Pending')).toBe(false)
    expect(isMutedStatus('InProgress')).toBe(false)
  })

  it('does not mute an unknown, null, or absent value', () => {
    expect(isMutedStatus('Archived')).toBe(false)
    expect(isMutedStatus(null)).toBe(false)
    expect(isMutedStatus(undefined)).toBe(false)
    expect(isMutedStatus('')).toBe(false)
  })

  it('exposes the muted set as exactly Cancelled', () => {
    expect([...MUTED_TASK_STATUSES]).toEqual(['Cancelled'])
  })
})

describe('the all-statuses filter option', () => {
  it('has a non-empty id', () => {
    // reka-ui's SelectItem (under the panel's USelect) throws on an empty-string
    // value, and null is "nothing chosen" rather than a choice — see
    // all-statuses-option.test.ts, which pins the throw.
    expect(ALL_TASK_STATUSES_OPTION.id).not.toBe('')
    expect(ALL_TASK_STATUSES_OPTION.id).not.toBeNull()
    expect(ALL_TASK_STATUSES_OPTION.id).toMatch(/^__.*__$/)
  })

  it('does not collide with a task status enum name', () => {
    const statuses = ['Pending', 'InProgress', 'Completed', 'Cancelled']
    expect(statuses).not.toContain(ALL_TASK_STATUSES_OPTION.id)
  })

  it('carries a label, because resting on it is a choice', () => {
    expect(ALL_TASK_STATUSES_OPTION.name).toBe('All statuses')
  })
})
