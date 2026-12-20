import type { UserRef } from '~~/layers/identity/types/access'
import type { ProjectLifecycle } from '../types/project'

/**
 * The steps of the project lifecycle stepper, read from the project's status and
 * the status transitions its activity log holds.
 *
 * Main path Draft → Proposal → Planned → InProgress → Completed. A Rejected or
 * Cancelled project FAILS ON THE STEP AFTER THE LAST ONE IT REACHED, carrying the
 * outcome, when it happened, who did it and the reason; the steps after that were
 * never reached. One rule for both, so Reject and Cancel read alike: Rejected →
 * Proposal done, Planned failed; cancelled while Planned → InProgress failed.
 *
 * "Reached" means the step has a log row. Draft is always reached (the project
 * exists), so a cancelled project older than the log fails right after Draft —
 * the step it was cancelled from is not stored anywhere. Rejection only leaves
 * Proposal, so it never needs the log to place itself.
 *
 * A done step with no log row (older than the log) is done, undated.
 */
export const LIFECYCLE_STEPS = ['Draft', 'Proposal', 'Planned', 'InProgress', 'Completed'] as const
export type LifecycleStepKey = typeof LIFECYCLE_STEPS[number]

export type LifecycleStepState = 'done' | 'current' | 'failed' | 'notReached' | 'upcoming'

export interface LifecycleStep {
  key: LifecycleStepKey
  state: LifecycleStepState
  /** When the step was entered — or, on a failed step, when the project ended. */
  at?: string
  actor?: UserRef | null
  /** On a failed step only: how the project ended. */
  outcome?: 'Rejected' | 'Cancelled'
  /** On a failed step only: why, when a reason was given. */
  reason?: string | null
}

/** The log names Draft by the act that makes it: `Created`. */
const rowName = (key: LifecycleStepKey) => (key === 'Draft' ? 'Created' : key)

export function deriveLifecycle(status: string | null | undefined, lifecycle: ProjectLifecycle | null): LifecycleStep[] {
  // Last row wins when a transition was logged twice.
  const rows = new Map((lifecycle?.entries ?? []).map((e) => [e.status, e]))
  const stamp = (name: string) => {
    const row = rows.get(name)
    return row ? { at: row.occurredOnUtc, actor: row.actor } : {}
  }

  if (status === 'Rejected' || status === 'Cancelled') {
    const reached = status === 'Rejected'
      ? LIFECYCLE_STEPS.indexOf('Proposal')
      : Math.max(0, ...LIFECYCLE_STEPS.map((k, i) => (rows.has(rowName(k)) ? i : 0)))
    const reason = status === 'Rejected' ? lifecycle?.rejectionReason : lifecycle?.cancellationReason
    return LIFECYCLE_STEPS.map((key, i): LifecycleStep => {
      if (i <= reached) return { key, state: 'done', ...stamp(rowName(key)) }
      if (i === reached + 1) return { key, state: 'failed', outcome: status, reason: reason ?? null, ...stamp(status) }
      return { key, state: 'notReached' }
    })
  }

  const current = LIFECYCLE_STEPS.indexOf(status as LifecycleStepKey)
  return LIFECYCLE_STEPS.map((key, i): LifecycleStep => {
    if (status === 'Completed' || i < current) return { key, state: 'done', ...stamp(rowName(key)) }
    if (i === current) return { key, state: 'current', ...stamp(rowName(key)) }
    return { key, state: 'upcoming' }
  })
}
