/**
 * The project lifecycle stepper's steps, read from the project's status and its lifecycle (the status
 * transitions the activity log holds). Main path Draft → Proposal → Planned → InProgress → Completed.
 * A rejected or cancelled project fails on the step AFTER the last one it reached.
 */
import { describe, expect, it } from 'vitest'
import { deriveLifecycle } from '~~/layers/projects/utils/project-lifecycle'
import type { ProjectLifecycle } from '~~/layers/projects/types/project'

const amina = { id: 'u1', name: 'Amina Yusuf' }

function lifecycle(entries: [string, string][], reasons: Partial<ProjectLifecycle> = {}): ProjectLifecycle {
  return {
    entries: entries.map(([status, occurredOnUtc]) => ({ status, occurredOnUtc, actor: amina })),
    rejectionReason: null,
    cancellationReason: null,
    ...reasons,
  }
}

const states = (steps: { state: string }[]) => steps.map((s) => s.state)

describe('deriveLifecycle', () => {
  it('names the five steps of the main path', () => {
    expect(deriveLifecycle('Draft', null).map((s) => s.key)).toEqual(['Draft', 'Proposal', 'Planned', 'InProgress', 'Completed'])
  })

  it('marks the steps before the status done, the status current and the rest upcoming', () => {
    expect(states(deriveLifecycle('Planned', null))).toEqual(['done', 'done', 'current', 'upcoming', 'upcoming'])
  })

  it('dates each reached step from its log row, with who moved it; Draft reads the Created row', () => {
    const steps = deriveLifecycle('Proposal', lifecycle([['Created', '2026-02-01T09:00:00Z'], ['Proposal', '2026-02-10T09:00:00Z']]))
    expect(steps[0]).toMatchObject({ state: 'done', at: '2026-02-01T09:00:00Z', actor: amina })
    expect(steps[1]).toMatchObject({ state: 'current', at: '2026-02-10T09:00:00Z', actor: amina })
  })

  it('leaves a done step with no log row undated', () => {
    const step = deriveLifecycle('Planned', lifecycle([]))[1]!
    expect(step.state).toBe('done')
    expect(step.at).toBeUndefined()
    expect(step.actor).toBeUndefined()
  })

  it('takes the last row when a transition was logged twice', () => {
    const steps = deriveLifecycle('Proposal', lifecycle([['Proposal', '2026-02-10T09:00:00Z'], ['Proposal', '2026-02-12T09:00:00Z']]))
    expect(steps[1]!.at).toBe('2026-02-12T09:00:00Z')
  })

  it('marks every step done on a completed project, with none current', () => {
    expect(states(deriveLifecycle('Completed', null))).toEqual(['done', 'done', 'done', 'done', 'done'])
  })

  it('fails a rejected project on Planned, with the reason, after Proposal', () => {
    const steps = deriveLifecycle('Rejected', lifecycle(
      [['Created', '2026-02-01T09:00:00Z'], ['Proposal', '2026-02-10T09:00:00Z'], ['Rejected', '2026-02-20T09:00:00Z']],
      { rejectionReason: 'Out of scope for the fund' },
    ))
    expect(states(steps)).toEqual(['done', 'done', 'failed', 'notReached', 'notReached'])
    expect(steps[2]).toMatchObject({ key: 'Planned', outcome: 'Rejected', at: '2026-02-20T09:00:00Z', actor: amina, reason: 'Out of scope for the fund' })
  })

  it('fails a rejected project on Planned even when the log holds nothing', () => {
    expect(states(deriveLifecycle('Rejected', lifecycle([])))).toEqual(['done', 'done', 'failed', 'notReached', 'notReached'])
  })

  it('fails a project cancelled while Planned on InProgress', () => {
    const steps = deriveLifecycle('Cancelled', lifecycle(
      [['Created', '2026-02-01T09:00:00Z'], ['Proposal', '2026-02-10T09:00:00Z'], ['Planned', '2026-02-24T09:00:00Z'], ['Cancelled', '2026-03-05T09:00:00Z']],
      { cancellationReason: 'Donor withdrew' },
    ))
    expect(states(steps)).toEqual(['done', 'done', 'done', 'failed', 'notReached'])
    expect(steps[3]).toMatchObject({ key: 'InProgress', outcome: 'Cancelled', at: '2026-03-05T09:00:00Z', reason: 'Donor withdrew' })
  })

  it('fails a cancelled project older than the log right after Draft', () => {
    const steps = deriveLifecycle('Cancelled', lifecycle([['Cancelled', '2026-03-05T09:00:00Z']], { cancellationReason: 'Donor withdrew' }))
    expect(states(steps)).toEqual(['done', 'failed', 'notReached', 'notReached', 'notReached'])
    expect(steps[1]).toMatchObject({ outcome: 'Cancelled', at: '2026-03-05T09:00:00Z', actor: amina, reason: 'Donor withdrew' })
  })

  it('fails a project cancelled from Draft on Proposal', () => {
    expect(states(deriveLifecycle('Cancelled', lifecycle([['Created', '2026-02-01T09:00:00Z'], ['Cancelled', '2026-02-02T09:00:00Z']]))))
      .toEqual(['done', 'failed', 'notReached', 'notReached', 'notReached'])
  })

  it('fails a project cancelled while in progress on Completed', () => {
    expect(states(deriveLifecycle('Cancelled', lifecycle([['InProgress', '2026-03-01T09:00:00Z'], ['Cancelled', '2026-04-01T09:00:00Z']]))))
      .toEqual(['done', 'done', 'done', 'done', 'failed'])
  })

  it('places a cancellation by the furthest step logged, across a gap in the log', () => {
    expect(states(deriveLifecycle('Cancelled', lifecycle([['Created', '2026-02-01T09:00:00Z'], ['Planned', '2026-02-24T09:00:00Z'], ['Cancelled', '2026-03-05T09:00:00Z']]))))
      .toEqual(['done', 'done', 'done', 'failed', 'notReached'])
  })

  it('shows every step upcoming when the status is unknown', () => {
    expect(states(deriveLifecycle(null, null))).toEqual(['upcoming', 'upcoming', 'upcoming', 'upcoming', 'upcoming'])
  })
})
