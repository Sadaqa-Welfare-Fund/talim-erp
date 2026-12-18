import { describe, expect, it } from 'vitest'
import { CalendarDate } from '@internationalized/date'
import { formatPickerDate, fromCalendarDate, toCalendarDate } from '~~/layers/shared/utils/datePickerFormat'

describe('datePickerFormat', () => {
  // `date-format="dd M yy"` in PrimeVue = two-digit day, short month, four-digit year.
  it('formats a date as dd M yy', () => {
    expect(formatPickerDate(new Date(2026, 8, 3), false)).toBe('03 Sep 2026')
  })

  it('appends 24-hour time when asked', () => {
    expect(formatPickerDate(new Date(2026, 8, 3, 14, 5), true)).toBe('03 Sep 2026 14:05')
  })

  it('formats null as empty', () => {
    expect(formatPickerDate(null, false)).toBe('')
  })

  it('round-trips through CalendarDate in local time', () => {
    const c = toCalendarDate(new Date(2026, 0, 31))!
    expect(c).toEqual(new CalendarDate(2026, 1, 31))
    expect(fromCalendarDate(c, null)).toEqual(new Date(2026, 0, 31))
  })

  it('keeps the time of the previous value when the day changes', () => {
    const prev = new Date(2026, 0, 1, 9, 30)
    expect(fromCalendarDate(new CalendarDate(2026, 2, 14), prev)).toEqual(new Date(2026, 1, 14, 9, 30))
  })
})
