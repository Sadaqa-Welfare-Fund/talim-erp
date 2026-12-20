import type { Ref } from 'vue'
import type { MeOverview } from '~~/layers/shared/types/me-overview'
import type { MeCalendarItem } from '~~/layers/shared/types/me-calendar'
import { TASK_PAGES } from '~~/layers/tasks/constants/task-routes'

export type DashboardKind = 'task' | 'project' | 'campaign'

export interface AgendaItem {
  id: string
  kind: DashboardKind
  label: string
  date: string
  status: string
  to: string
}

/** One coloured dot on a calendar day: a kind present that day. */
export interface CalendarDot {
  kind: DashboardKind
  /** At least one item of this kind that day is overdue (or delayed). */
  overdue: boolean
}

/** A calendar day's marks: one dot per kind, plus the item count for its label. */
export interface CalendarDay {
  count: number
  dots: CalendarDot[]
}

/** A calendar item as the day panel draws it. */
export interface CalendarRow {
  id: string
  kind: DashboardKind
  label: string
  date: string
  status: string
  to: string
  /** Task overdue, or project/campaign delayed. */
  isOverdue: boolean
  /** Task only. */
  priority: string | null
  /** Project only. */
  isPaused: boolean | null
}

export interface AttentionItem {
  kind: DashboardKind
  count: number
  label: string
  tone: 'danger' | 'warn'
  to: string
}

/**
 * A `tasks.dueSoon` row whose day is TODAY — sourced from the raw overview
 * row rather than `AgendaItem`, because `AgendaItem` merges three different
 * shapes (task/project/campaign) down to their common fields and drops
 * `priority` in the process. `MeDueToday` needs priority, so this reads
 * `overview.tasks.dueSoon` directly instead.
 */
export interface DueTodayTask {
  id: string
  title: string
  dueAt: string
  priority: string
  status: string
  to: string
}

/** List page per kind — for attention chips, whose counts carry no id. */
const ROUTE: Record<DashboardKind, string> = {
  task: '/tasks',
  project: '/projects',
  campaign: '/campaigns',
}

/**
 * The screen of ONE item. Tasks have no standalone page: the tasks screen with
 * the task selected opens it in `TaskPane`.
 */
export function itemLink(kind: DashboardKind, id: string): string {
  if (kind === 'task') return TASK_PAGES.selected(id)
  return `${ROUTE[kind]}/${encodeURIComponent(id)}`
}

export type PriorityTone = 'neutral' | 'info' | 'warn' | 'danger'

const PRIORITY_TONES: Record<string, PriorityTone> = {
  Low: 'neutral',
  Medium: 'info',
  High: 'warn',
  Urgent: 'danger',
}

/**
 * A task priority's chip tone, for every dashboard row that shows one. Kept
 * here rather than imported from the tasks layer's own `priorityTone`: the
 * dashboard does not reach into peer layers for presentation.
 */
export function priorityTone(priority: string): PriorityTone {
  return PRIORITY_TONES[priority] ?? 'neutral'
}

export function useMeDashboard(overview: Ref<MeOverview | null>, calendarItems: Ref<MeCalendarItem[]>) {
  const { toIsoDate } = useAppFormatters()

  const agenda = computed<AgendaItem[]>(() => {
    const o = overview.value
    if (!o) return []
    const items: AgendaItem[] = [
      ...o.tasks.dueSoon.map(t => ({ id: t.id, kind: 'task' as const, label: t.title, date: t.dueAt, status: t.status, to: itemLink('task', t.id) })),
      ...o.projects.dueSoon.map(p => ({ id: p.id, kind: 'project' as const, label: p.title, date: p.endDate, status: p.status, to: itemLink('project', p.id) })),
      ...o.campaigns.dueSoon.map(c => ({ id: c.id, kind: 'campaign' as const, label: c.name, date: c.endDate, status: c.status, to: itemLink('campaign', c.id) })),
    ]
    return items.sort((a, b) => a.date.localeCompare(b.date))
  })

  /**
   * The calendar store's items bucketed by LOCAL day (`toIsoDate`): the server
   * sends instants and never decides what a day is. Server order (date, kind,
   * id) is kept within a day.
   */
  const calendarByDay = computed<Record<string, CalendarRow[]>>(() => {
    const map: Record<string, CalendarRow[]> = {}
    for (const i of calendarItems.value) {
      const day = toIsoDate(new Date(i.date))
      const rows = map[day] ?? (map[day] = [])
      rows.push({
        id: i.id, kind: i.kind, label: i.title, date: i.date, status: i.status,
        to: itemLink(i.kind, i.id), isOverdue: i.isOverdue, priority: i.priority, isPaused: i.isPaused,
      })
    }
    return map
  })

  /** One dot per kind present on a day — alert-toned if any of them is overdue. */
  const pinMap = computed<Record<string, CalendarDay>>(() => {
    const map: Record<string, CalendarDay> = {}
    for (const [day, rows] of Object.entries(calendarByDay.value)) {
      const dots: CalendarDot[] = []
      for (const r of rows) {
        const dot = dots.find((d) => d.kind === r.kind)
        if (dot) dot.overdue ||= r.isOverdue
        else dots.push({ kind: r.kind, overdue: r.isOverdue })
      }
      map[day] = { count: rows.length, dots }
    }
    return map
  })

  /**
   * `tasks.dueSoon` (the next 7 days, upcoming only — never overdue, see
   * `MeOverview.tasks.dueSoon`) narrowed to rows whose day is today, by the
   * SAME `toIsoDate` comparison `pinMap` above uses to bucket the agenda by
   * day. Overdue tasks are counts-only in the payload (`tasks.overdue`), not
   * rows, so they cannot and do not appear here — this is due-soon only.
   */
  const dueToday = computed<DueTodayTask[]>(() => {
    const o = overview.value
    if (!o) return []
    const todayIso = toIsoDate(new Date())
    return o.tasks.dueSoon
      .filter((t) => toIsoDate(new Date(t.dueAt)) === todayIso)
      .map((t) => ({ id: t.id, title: t.title, dueAt: t.dueAt, priority: t.priority, status: t.status, to: itemLink('task', t.id) }))
  })

  /**
   * The caller's overdue tasks as rows (names), not just the `tasks.overdue`
   * count. Sourced from `tasks.overdueItems` (top few, oldest-overdue first,
   * provided by the backend). Reuses the `DueTodayTask` row shape — it is a
   * generic per-task row, not specific to "today".
   */
  const overdueTasks = computed<DueTodayTask[]>(() => {
    const o = overview.value
    if (!o) return []
    return o.tasks.overdueItems.map((t) => ({
      id: t.id, title: t.title, dueAt: t.dueAt, priority: t.priority, status: t.status, to: itemLink('task', t.id),
    }))
  })

  const attention = computed<AttentionItem[]>(() => {
    const o = overview.value
    if (!o) return []
    const out: AttentionItem[] = []
    if (o.tasks.overdue > 0) out.push({ kind: 'task', count: o.tasks.overdue, label: `${o.tasks.overdue} task${o.tasks.overdue === 1 ? '' : 's'} overdue`, tone: 'danger', to: ROUTE.task })
    if (o.tasks.blocked > 0) out.push({ kind: 'task', count: o.tasks.blocked, label: `${o.tasks.blocked} task${o.tasks.blocked === 1 ? '' : 's'} blocked`, tone: 'warn', to: ROUTE.task })
    if (o.projects.delayed > 0) out.push({ kind: 'project', count: o.projects.delayed, label: `${o.projects.delayed} project${o.projects.delayed === 1 ? '' : 's'} delayed`, tone: 'warn', to: ROUTE.project })
    if (o.campaigns.delayed > 0) out.push({ kind: 'campaign', count: o.campaigns.delayed, label: `${o.campaigns.delayed} campaign${o.campaigns.delayed === 1 ? '' : 's'} delayed`, tone: 'warn', to: ROUTE.campaign })
    return out
  })

  return { agenda, pinMap, calendarByDay, attention, dueToday, overdueTasks }
}
