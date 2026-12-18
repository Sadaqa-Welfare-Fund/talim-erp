/**
 * "New task on this day": which days offer it, and the due instant it presets.
 * Local wall-clock rules, so TZ is pinned (a DST zone) and restored.
 */
import { afterAll, beforeAll, describe, expect, it } from 'vitest'
import { canCreateOn, presetDueAt } from '~~/layers/dashboard/utils/day-preset'

let savedTz: string | undefined
beforeAll(() => { savedTz = process.env.TZ; process.env.TZ = 'Australia/Sydney' })
afterAll(() => {
  if (savedTz === undefined) delete process.env.TZ
  else process.env.TZ = savedTz
})

const at = (h: number, min = 0) => new Date(2026, 11, 9, h, min) // 9 Dec 2026, local

describe('canCreateOn', () => {
  it('offers today and future days, never past ones', () => {
    expect(canCreateOn('2026-12-09', at(23, 30))).toBe(true)
    expect(canCreateOn('2026-12-10', at(9))).toBe(true)
    expect(canCreateOn('2027-01-01', at(9))).toBe(true)
    expect(canCreateOn('2026-12-08', at(0, 1))).toBe(false)
    expect(canCreateOn('2025-12-31', at(9))).toBe(false)
  })
})

describe('presetDueAt', () => {
  it('is 17:00 local on a future day', () => {
    expect(presetDueAt('2026-12-12', at(9))).toEqual(new Date(2026, 11, 12, 17, 0))
  })

  it('is 17:00 today while that is still ahead', () => {
    expect(presetDueAt('2026-12-09', at(16, 59))).toEqual(new Date(2026, 11, 9, 17, 0))
  })

  it('is the next full hour today from 17:00 on', () => {
    expect(presetDueAt('2026-12-09', at(17, 0))).toEqual(new Date(2026, 11, 9, 18, 0))
    expect(presetDueAt('2026-12-09', at(18, 37))).toEqual(new Date(2026, 11, 9, 19, 0))
  })

  it('stays on today at 23:00 rather than rolling past midnight', () => {
    expect(presetDueAt('2026-12-09', at(23, 10))).toEqual(new Date(2026, 11, 9, 23, 0))
  })

  it('builds the day locally — not from new Date("YYYY-MM-DD"), which is UTC', () => {
    // In Sydney, new Date('2026-12-12') is 12 Dec 11:00 local — the hour would be wrong.
    const d = presetDueAt('2026-12-12', at(9))
    expect([d.getFullYear(), d.getMonth(), d.getDate(), d.getHours()]).toEqual([2026, 11, 12, 17])
  })
})
