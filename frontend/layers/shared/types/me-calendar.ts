/**
 * `GET /api/srm/me/calendar?from&to` — the caller's own dated items in a
 * half-open instant window: tasks assigned to them (by `dueAt`), projects and
 * campaigns they manage (by `Period.EndDate`). Terminal statuses are absent;
 * a module the caller cannot read is silently omitted.
 */
export type MeCalendarKind = 'task' | 'project' | 'campaign'

export interface MeCalendarItem {
  kind: MeCalendarKind
  id: string
  /** Task/project title; campaign name. */
  title: string
  /** UTC instant. The client buckets it by LOCAL day. */
  date: string
  /** `due` = a task's `dueAt`; `end` = a project/campaign's end date. */
  dateKind: 'due' | 'end'
  status: string
  /** Task overdue, or project/campaign delayed — the domain's own rule. */
  isOverdue: boolean
  /** Task only, else null. */
  priority: string | null
  /** Task only, else null. */
  isBlocked: boolean | null
  /** Project only, else null. */
  isPaused: boolean | null
}

export interface MeCalendar {
  from: string
  to: string
  items: MeCalendarItem[]
}
