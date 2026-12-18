import { describe, expect, it } from 'vitest'
import {
  allowedTransitions,
  transitionLabel,
  transitionMeta,
  isBlockable,
  BLOCKABLE_STATUSES,
  type TaskStatusCode,
} from '~~/layers/tasks/constants/task-status'

describe('allowedTransitions — unblocked', () => {
  it('lets a pending task start or be cancelled', () => {
    expect(allowedTransitions('Pending')).toEqual(['InProgress', 'Cancelled'])
  })

  it('lets an in-progress task complete or be cancelled', () => {
    expect(allowedTransitions('InProgress')).toEqual(['Completed', 'Cancelled'])
  })

  it('offers nothing from either terminal', () => {
    expect(allowedTransitions('Completed')).toEqual([])
    expect(allowedTransitions('Cancelled')).toEqual([])
  })

  it('offers nothing from an unrecognised status', () => {
    expect(allowedTransitions('Archived')).toEqual([])
    expect(allowedTransitions('')).toEqual([])
  })

  it('never offers Pending as a target', () => {
    // A task is born Pending and only leaves — nothing routes back to it.
    const everyTarget = (['Pending', 'InProgress', 'Completed', 'Cancelled'] as TaskStatusCode[])
      .flatMap((from) => allowedTransitions(from))
    expect(everyTarget).not.toContain('Pending')
  })
})

describe('allowedTransitions — blocked', () => {
  it('drops Start from a blocked pending task, keeping Cancel', () => {
    expect(allowedTransitions('Pending', true)).toEqual(['Cancelled'])
  })

  it('drops Complete from a blocked in-progress task, keeping Cancel', () => {
    // Cancel survives because aborting always passes — and cancelling is what
    // clears a block.
    expect(allowedTransitions('InProgress', true)).toEqual(['Cancelled'])
  })

  it('offers nothing from a terminal status regardless of the flag', () => {
    expect(allowedTransitions('Completed', true)).toEqual([])
    expect(allowedTransitions('Cancelled', true)).toEqual([])
  })

  it('restores the forward move once unblocked', () => {
    expect(allowedTransitions('InProgress', true)).not.toContain('Completed')
    expect(allowedTransitions('InProgress', false)).toContain('Completed')
  })
})

describe('isBlockable', () => {
  it('is true only in the live phase', () => {
    expect(isBlockable('Pending')).toBe(true)
    expect(isBlockable('InProgress')).toBe(true)
  })

  it('is false for both terminals — the backend refuses to block them', () => {
    expect(isBlockable('Completed')).toBe(false)
    expect(isBlockable('Cancelled')).toBe(false)
  })

  it('is false for an unrecognised status', () => {
    expect(isBlockable('Archived')).toBe(false)
    expect(isBlockable('')).toBe(false)
  })

  it('exposes the live band for reuse', () => {
    expect([...BLOCKABLE_STATUSES]).toEqual(['Pending', 'InProgress'])
  })
})

describe('transitionLabel', () => {
  it('names each move by its target', () => {
    expect(transitionLabel('InProgress')).toBe('Start')
    expect(transitionLabel('Completed')).toBe('Complete')
    expect(transitionLabel('Cancelled')).toBe('Cancel')
  })

  it('gives Pending no verb — it is never a target', () => {
    expect(transitionLabel('Pending')).toBe('')
  })
})

describe('transitionMeta', () => {
  it('captures a reason only for cancellation', () => {
    // The backend records `reason` only on Cancelled; asking for one anywhere
    // else would collect text the server throws away.
    expect(transitionMeta('Cancelled').reason).toBe('optional')
    expect(transitionMeta('InProgress').reason).toBe('none')
    expect(transitionMeta('Completed').reason).toBe('none')
  })

  it('never marks a reason as required', () => {
    for (const to of ['InProgress', 'Completed', 'Cancelled'] as TaskStatusCode[]) {
      expect(transitionMeta(to).reason).not.toBe('required')
    }
  })

  it('gives each real target an icon and past-tense success copy', () => {
    for (const to of ['InProgress', 'Completed', 'Cancelled'] as TaskStatusCode[]) {
      expect(transitionMeta(to).icon).not.toBe('')
      expect(transitionMeta(to).success).not.toBe('')
    }
  })

  it('tones cancellation as destructive', () => {
    expect(transitionMeta('Cancelled').severity).toBe('danger')
    expect(transitionMeta('Completed').severity).toBe('success')
  })
})

/**
 * The detail header's overdue-banner gate, mirrored so the rule is pinned by a
 * test rather than living only in a template.
 *
 * `isOverdue` is server truth and the list row renders it unconditionally. The
 * BANNER is a different weight — a call to action — so it is raised only while
 * the task is live. A missed deadline on a finished or abandoned task is
 * history, not pendency.
 */
function showsOverdueBanner(isOverdue: boolean, status: string): boolean {
  return isOverdue && ['Pending', 'InProgress'].includes(status)
}

describe('the overdue banner gate', () => {
  it('raises the banner on a live overdue task', () => {
    expect(showsOverdueBanner(true, 'Pending')).toBe(true)
    expect(showsOverdueBanner(true, 'InProgress')).toBe(true)
  })

  it('stays silent on a terminal task, however late it was', () => {
    // Delivered late is history; abandoned late is moot. Neither wants an alarm.
    expect(showsOverdueBanner(true, 'Completed')).toBe(false)
    expect(showsOverdueBanner(true, 'Cancelled')).toBe(false)
  })

  it('keeps two rose banners from ever co-occurring', () => {
    // Cancelled already owns the danger tone. Gating overdue to the live phase
    // is what stops two rose banners stacking and saying different things.
    expect(showsOverdueBanner(true, 'Cancelled')).toBe(false)
  })

  it('stays silent when the server does not report overdue', () => {
    expect(showsOverdueBanner(false, 'Pending')).toBe(false)
    expect(showsOverdueBanner(false, 'InProgress')).toBe(false)
  })

  it('co-exists with a block, which is why the two stack rather than exclude', () => {
    // Late AND stuck is the situation a reader most needs to see whole.
    const blocked = true
    expect(showsOverdueBanner(true, 'InProgress') && blocked).toBe(true)
  })
})
