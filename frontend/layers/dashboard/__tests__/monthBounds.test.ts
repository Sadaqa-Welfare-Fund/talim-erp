/**
 * `monthBounds` turns a LOCAL month into the instants the calendar endpoint
 * takes: local midnight of the 1st up to local midnight of the next 1st.
 *
 * `vitest.config.ts` fixes no TZ, so each case pins `process.env.TZ` itself
 * (Node re-reads it on assignment) and restores it afterwards — without that a
 * UTC machine would pass the DST cases while proving nothing.
 */
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { monthBounds } from '~~/layers/dashboard/utils/month-bounds'

let savedTz: string | undefined
beforeEach(() => { savedTz = process.env.TZ })
afterEach(() => {
  if (savedTz === undefined) delete process.env.TZ
  else process.env.TZ = savedTz
})

describe('monthBounds', () => {
  it('spans local midnight to local midnight in a month with no DST change', () => {
    process.env.TZ = 'Europe/London'
    // month is 0-based, like Date#getMonth
    expect(monthBounds(2026, 0)).toEqual({ from: '2026-01-01T00:00:00.000Z', to: '2026-02-01T00:00:00.000Z' })
  })

  it('keeps local midnight across a DST change inside the month (London, March)', () => {
    process.env.TZ = 'Europe/London'
    // 1 Mar is GMT, 1 Apr is BST (UTC+1): local midnight is 23:00Z the day before.
    expect(monthBounds(2026, 2)).toEqual({ from: '2026-03-01T00:00:00.000Z', to: '2026-03-31T23:00:00.000Z' })
  })

  it('keeps local midnight across a DST change inside the month (Sydney, April)', () => {
    process.env.TZ = 'Australia/Sydney'
    // 1 Apr is AEDT (UTC+11), 1 May is AEST (UTC+10).
    expect(monthBounds(2026, 3)).toEqual({ from: '2026-03-31T13:00:00.000Z', to: '2026-04-30T14:00:00.000Z' })
  })

  it('rolls December over into January of the next year', () => {
    process.env.TZ = 'Australia/Sydney'
    expect(monthBounds(2026, 11)).toEqual({ from: '2026-11-30T13:00:00.000Z', to: '2026-12-31T13:00:00.000Z' })
  })

  it('returns strings, never Date objects, so ufo cannot JSON-quote them', () => {
    const { from, to } = monthBounds(2026, 5)
    expect(typeof from).toBe('string')
    expect(typeof to).toBe('string')
  })
})
