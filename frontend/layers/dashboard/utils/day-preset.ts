/** The usual end of a working day — the preset due time for a new task. */
const PRESET_HOUR = 17
const LAST_HOUR = 23

function parseDay(isoDay: string): [number, number, number] {
  const [y, m, d] = isoDay.split('-').map(Number) as [number, number, number]
  return [y, m - 1, d]
}

function sameLocalDay(a: Date, b: Date): boolean {
  return a.getFullYear() === b.getFullYear() && a.getMonth() === b.getMonth() && a.getDate() === b.getDate()
}

/**
 * Whether a calendar day offers "New task on this day": today and later only.
 * A task created on a past day would be born overdue — back-dated tasks are
 * still created from the Tasks page.
 */
export function canCreateOn(isoDay: string, now: Date = new Date()): boolean {
  const [y, m, d] = parseDay(isoDay)
  return new Date(y, m, d) >= new Date(now.getFullYear(), now.getMonth(), now.getDate())
}

/**
 * The due instant a task created from `isoDay` starts with: 17:00 local. On
 * TODAY from 17:00 on, the next full hour instead (18:37 → 19:00), capped at
 * 23:00 so it never rolls into tomorrow.
 *
 * Built with `new Date(y, m, d, h)` — `new Date('YYYY-MM-DD')` parses as UTC
 * midnight and would land on the wrong hour, or day, off UTC.
 */
export function presetDueAt(isoDay: string, now: Date = new Date()): Date {
  const [y, m, d] = parseDay(isoDay)
  const day = new Date(y, m, d)
  if (!sameLocalDay(day, now) || now.getHours() < PRESET_HOUR) return new Date(y, m, d, PRESET_HOUR)
  return new Date(y, m, d, Math.min(now.getHours() + 1, LAST_HOUR))
}
