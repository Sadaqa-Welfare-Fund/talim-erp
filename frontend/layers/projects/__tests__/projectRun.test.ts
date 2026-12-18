/**
 * The run on a project row: where today sits inside the project's own window,
 * read from the list row alone. Unlike a campaign, Delayed and Paused are the
 * ROW'S OWN FLAGS (server clock) — never recounted here — and a project may
 * have no end date (ongoing, never late) or no dates at all.
 */
import { describe, expect, it } from 'vitest'
import { projectRun } from '~~/layers/projects/utils/project-run'

const TODAY = new Date(2026, 11, 1) // 1 Dec 2026, local midnight

function row(status: string, startDate: string | null, endDate: string | null, flags: { isPaused?: boolean, isDelayed?: boolean } = {}) {
  return {
    status: { id: status, name: status, code: null },
    startDate,
    endDate,
    isPaused: flags.isPaused ?? false,
    isDelayed: flags.isDelayed ?? false,
  }
}

describe('projectRun', () => {
  it('counts the days left on a project in progress and fills the elapsed share', () => {
    // 1 Nov → 28 Feb is 120 days; 1 Dec is day 31.
    expect(projectRun(row('InProgress', '2026-11-01', '2027-02-28'), TODAY))
      .toEqual({ tone: 'running', label: '89 days left', fill: 26 })
  })

  it('says it is the last day on the end date', () => {
    expect(projectRun(row('InProgress', '2026-11-01', '2026-12-01'), TODAY))
      .toEqual({ tone: 'running', label: 'Last day', fill: 100 })
  })

  it('reads a project with no end date as ongoing, never late', () => {
    expect(projectRun(row('InProgress', '2026-04-01', null), TODAY))
      .toEqual({ tone: 'ongoing', label: 'Ongoing', fill: 100 })
  })

  it('takes Delayed from the row flag and counts the days past the end', () => {
    expect(projectRun(row('InProgress', '2026-10-12', '2026-11-20', { isDelayed: true }), TODAY))
      .toEqual({ tone: 'overdue', label: 'Delayed · 11 days', fill: 100 })
  })

  it('does not call a project delayed on its dates alone', () => {
    // Past its end, but the server has not flagged it: the flag decides.
    expect(projectRun(row('InProgress', '2026-10-12', '2026-11-20'), TODAY).tone).not.toBe('overdue')
  })

  it('reads a paused project as paused, the bar stopped where today sits', () => {
    expect(projectRun(row('InProgress', '2026-11-01', '2027-02-28', { isPaused: true, isDelayed: true }), TODAY))
      .toEqual({ tone: 'paused', label: 'Paused', fill: 26 })
  })

  it('counts down to the start of a project not yet begun', () => {
    expect(projectRun(row('Planned', '2027-01-15', '2027-04-15'), TODAY))
      .toEqual({ tone: 'upcoming', label: 'Starts in 45 days', fill: 0 })
    expect(projectRun(row('Proposal', '2026-12-01', '2027-04-15'), TODAY).label).toBe('Starts today')
  })

  it('flags a project not started whose start date has passed', () => {
    expect(projectRun(row('Planned', '2026-11-20', '2027-03-30'), TODAY))
      .toEqual({ tone: 'overdue', label: 'Start date passed', fill: 0 })
  })

  it('reads a completed project by its end date', () => {
    expect(projectRun(row('Completed', '2026-09-01', '2026-11-15'), TODAY))
      .toEqual({ tone: 'ended', label: 'Ended 15 Nov', fill: 100 })
    expect(projectRun(row('Completed', '2025-01-01', '2025-03-04'), TODAY).label).toBe('Ended 4 Mar 2025')
  })

  it('says a rejected or cancelled project was not delivered', () => {
    expect(projectRun(row('Cancelled', '2026-05-20', '2026-06-30'), TODAY))
      .toEqual({ tone: 'closed', label: 'Not delivered', fill: 0 })
    expect(projectRun(row('Rejected', '2027-01-01', '2027-02-01'), TODAY).label).toBe('Not delivered')
  })

  it('has nothing to say about a project with no dates yet', () => {
    expect(projectRun(row('Draft', null, null), TODAY))
      .toEqual({ tone: 'undated', label: '', fill: 0 })
  })

  it('ignores a time part on the wire dates', () => {
    expect(projectRun(row('InProgress', '2026-11-01T00:00:00', '2027-02-28T00:00:00'), TODAY).label).toBe('89 days left')
  })
})
