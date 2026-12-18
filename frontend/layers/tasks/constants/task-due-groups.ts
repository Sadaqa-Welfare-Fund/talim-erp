/**
 * The tasks list's due-date groups — Overdue, Today, This week, Later — in the
 * viewer's own calendar.
 *
 * Overdue is the SERVER's flag (`isOverdue`), never recomputed here: the client
 * clock and the server's would disagree, and a row would contradict the filter
 * that selected it. The other three are calendar buckets of `dueAt` against the
 * viewer's local date: Today is today's date even once its time has passed;
 * This week runs from tomorrow to the end of Sunday (weeks start on Monday);
 * Later is everything after.
 *
 * Grouping is applied to the page on screen, in the server's order (`dueAt`
 * ascending), so a group can carry on to the next page — which is why group
 * headers carry no count.
 */

export type DueGroupKey = 'overdue' | 'today' | 'week' | 'later'

export interface DueGroup<T> {
  key: DueGroupKey
  label: string
  items: T[]
}

const LABELS: Record<DueGroupKey, string> = {
  overdue: 'Overdue',
  today: 'Today',
  week: 'This week',
  later: 'Later',
}

const ORDER: DueGroupKey[] = ['overdue', 'today', 'week', 'later']

function startOfDay(d: Date): Date {
  return new Date(d.getFullYear(), d.getMonth(), d.getDate())
}

/** Midnight that starts next Monday: the exclusive end of "This week". */
function startOfNextWeek(now: Date): Date {
  const today = startOfDay(now)
  const daysSinceMonday = (today.getDay() + 6) % 7
  return new Date(today.getFullYear(), today.getMonth(), today.getDate() - daysSinceMonday + 7)
}

export function dueGroup(task: { dueAt: string, isOverdue: boolean }, now: Date = new Date()): DueGroupKey {
  if (task.isOverdue) return 'overdue'
  const due = new Date(task.dueAt)
  const today = startOfDay(now)
  const tomorrow = new Date(today.getFullYear(), today.getMonth(), today.getDate() + 1)
  if (due < tomorrow) return 'today'
  if (due < startOfNextWeek(now)) return 'week'
  return 'later'
}

export function groupByDue<T extends { dueAt: string, isOverdue: boolean }>(items: T[], now: Date = new Date()): DueGroup<T>[] {
  const buckets = new Map<DueGroupKey, T[]>()
  for (const item of items) {
    const key = dueGroup(item, now)
    const bucket = buckets.get(key)
    if (bucket) bucket.push(item)
    else buckets.set(key, [item])
  }
  return ORDER.filter((key) => buckets.has(key)).map((key) => ({ key, label: LABELS[key], items: buckets.get(key)! }))
}

/**
 * The due date as its group needs it: the 24-hour time for Today (the app's
 * clock, `formatDateTime`), weekday and day for This week, day and month
 * otherwise. The row is too narrow for the full `DD/MM/YYYY HH:mm`.
 */
export function dueLabel(dueAt: string, group: DueGroupKey): string {
  const due = new Date(dueAt)
  if (group === 'today')
    return due.toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit', hour12: false })
  if (group === 'week')
    return `${due.toLocaleDateString('en-GB', { weekday: 'short' })} ${due.getDate()}`
  return due.toLocaleDateString('en-GB', { day: '2-digit', month: 'short' })
}
