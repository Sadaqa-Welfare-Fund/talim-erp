import { CalendarDate } from '@internationalized/date'

/**
 * Pure helpers behind AppDatePicker. The app's date model is a local `Date`
 * (what PrimeVue's DatePicker bound); Nuxt UI's calendar speaks
 * `CalendarDate`. Conversions stay in LOCAL time on purpose — a UTC round trip
 * would move a date picked late in the evening to the next day in Australia.
 */
const MONTHS = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec']
const pad = (n: number) => String(n).padStart(2, '0')

/** PrimeVue `dd M yy` (+ ` HH:mm` for show-time), e.g. `03 Sep 2026 14:05`. */
export function formatPickerDate(d: Date | null, withTimePart: boolean): string {
  if (!d) return ''
  const date = `${pad(d.getDate())} ${MONTHS[d.getMonth()]} ${d.getFullYear()}`
  return withTimePart ? `${date} ${pad(d.getHours())}:${pad(d.getMinutes())}` : date
}

export function toCalendarDate(d: Date | null): CalendarDate | undefined {
  return d ? new CalendarDate(d.getFullYear(), d.getMonth() + 1, d.getDate()) : undefined
}

/** A picked day, carrying over the time of day the previous value had (for show-time pickers). */
export function fromCalendarDate(c: CalendarDate, keepTimeOf: Date | null): Date {
  return new Date(c.year, c.month - 1, c.day, keepTimeOf?.getHours() ?? 0, keepTimeOf?.getMinutes() ?? 0)
}
