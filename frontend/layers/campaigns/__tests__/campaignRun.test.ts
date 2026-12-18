/**
 * The run: where today sits inside a campaign's own window, read from the list
 * row alone (startDate, endDate, status). Amber is the act-on-me state: an
 * Active campaign past its end, or a Draft/Planned one whose start has passed.
 */
import { describe, expect, it } from 'vitest'
import { campaignLength, campaignRun } from '~~/layers/campaigns/utils/campaign-run'

const TODAY = new Date(2026, 11, 1) // 1 Dec 2026, local midnight

const row = (status: string, startDate: string, endDate: string) => ({
  status: { id: status, name: status, code: null },
  startDate,
  endDate,
})

describe('campaignRun', () => {
  it('counts the days left on a running campaign and fills the elapsed share', () => {
    // 1 Nov → 28 Feb is 120 days; 1 Dec is day 31.
    const run = campaignRun(row('Active', '2026-11-01', '2027-02-28'), TODAY)
    expect(run).toEqual({ tone: 'running', label: '89 days left', fill: 26 })
  })

  it('says it is the last day on the end date', () => {
    const run = campaignRun(row('Active', '2026-11-01', '2026-12-01'), TODAY)
    expect(run.label).toBe('Last day')
    expect(run.fill).toBe(100)
  })

  it('singularises one day left', () => {
    expect(campaignRun(row('Active', '2026-11-01', '2026-12-02'), TODAY).label).toBe('1 day left')
  })

  it('flags an active campaign past its end date', () => {
    const run = campaignRun(row('Active', '2026-03-01', '2026-11-27'), TODAY)
    expect(run).toEqual({ tone: 'overdue', label: 'Past end · 4 days', fill: 100 })
  })

  it('counts down to a draft or planned start', () => {
    expect(campaignRun(row('Planned', '2027-01-15', '2027-04-15'), TODAY))
      .toEqual({ tone: 'upcoming', label: 'Starts in 45 days', fill: 0 })
    expect(campaignRun(row('Draft', '2026-12-02', '2027-04-15'), TODAY).label).toBe('Starts in 1 day')
  })

  it('flags a draft or planned campaign whose start date has passed', () => {
    const run = campaignRun(row('Draft', '2026-11-20', '2027-03-30'), TODAY)
    expect(run).toEqual({ tone: 'overdue', label: 'Start date passed', fill: 0 })
  })

  it('treats a start date of today as passed only once it is behind us', () => {
    expect(campaignRun(row('Planned', '2026-12-01', '2027-03-30'), TODAY).label).toBe('Starts today')
  })

  it('reads a completed or archived campaign by its end date', () => {
    expect(campaignRun(row('Completed', '2026-05-20', '2026-06-30'), TODAY))
      .toEqual({ tone: 'ended', label: 'Ended 30 Jun', fill: 100 })
    expect(campaignRun(row('Archived', '2025-01-01', '2025-03-04'), TODAY).label).toBe('Ended 4 Mar 2025')
  })

  it('ignores a time part on the wire dates', () => {
    const run = campaignRun(row('Active', '2026-11-01T00:00:00', '2027-02-28T00:00:00'), TODAY)
    expect(run.label).toBe('89 days left')
  })
})

describe('campaignLength', () => {
  it('counts both the first and the last day', () => {
    expect(campaignLength({ startDate: '2027-01-15', endDate: '2027-01-29' })).toBe('15 days')
  })

  it('singularises a one-day campaign', () => {
    expect(campaignLength({ startDate: '2027-01-15T00:00:00', endDate: '2027-01-15T00:00:00' })).toBe('1 day')
  })
})
