/**
 * `useAppFormatters` is a Nuxt auto-import, but in this Vitest environment
 * (`@nuxt/test-utils/config`) the auto-import transform rewrites the bare call
 * into a real import from the composable's module — so `vi.stubGlobal` never
 * gets a look-in; the composable holds a direct reference to the real
 * `toIsoDate`, which is LOCAL-time-based (`getFullYear/getMonth/getDate`) and
 * shifts the day grouping on any non-UTC machine. `vi.mock` on the real module
 * path is what actually intercepts it — the same pattern already used in
 * `layers/interactions/__tests__/InteractionFeed.test.ts` for `useSrmAccess`.
 */
import { describe, expect, it, vi } from 'vitest'

vi.mock('~~/layers/shared/composables/useAppFormatters', () => ({
  useAppFormatters: () => ({ toIsoDate: (d: Date) => d.toISOString().slice(0, 10) }),
}))

import { ref } from 'vue'
import { useMeDashboard } from '~~/layers/dashboard/composables/useMeDashboard'
import type { MeOverview } from '~~/layers/shared/types/me-overview'
import type { MeCalendarItem } from '~~/layers/shared/types/me-calendar'

const overview: MeOverview = {
  generatedAt: '2026-08-14T05:47:07Z',
  tasks: { open: 4, overdue: 1, blocked: 0, dueSoonCount: 1, dueSoon: [{ id: 't1', title: 'Fix contacts', dueAt: '2026-08-15T05:16:00Z', priority: 'Low', status: 'Pending' }], overdueItems: [{ id: 'o1', title: 'Late A', dueAt: '2026-08-10T09:00:00Z', priority: 'High', status: 'Pending' }] },
  projects: { total: 2, active: 2, delayed: 1, dueSoonCount: 1, dueSoon: [{ id: 'p1', title: 'project 1', endDate: '2026-08-15T14:00:00Z', status: 'Draft' }] },
  campaigns: { total: 2, active: 2, delayed: 0, dueSoonCount: 1, dueSoon: [{ id: 'c1', name: 'Qurban 2027', endDate: '2026-08-14T14:00:00Z', status: 'Active' }] },
}

const row = (o: Partial<MeCalendarItem> & Pick<MeCalendarItem, 'kind' | 'id' | 'title' | 'date'>): MeCalendarItem => ({
  dateKind: o.kind === 'task' ? 'due' : 'end', status: 'Pending', isOverdue: false,
  priority: null, isBlocked: null, isPaused: null, ...o,
})

// Server order: date, then kind, then id.
const calendar: MeCalendarItem[] = [
  row({ kind: 'task', id: 'ct1', title: 'Late call', date: '2026-12-09T08:00:00Z', isOverdue: true, priority: 'High', isBlocked: false }),
  row({ kind: 'project', id: 'cp1', title: 'Wells', date: '2026-12-09T13:00:00Z', status: 'Active', isPaused: true }),
  row({ kind: 'task', id: 'ct2', title: 'Send deck', date: '2026-12-09T15:00:00Z', priority: 'Low', isBlocked: false }),
  row({ kind: 'campaign', id: 'cc1', title: 'Winter', date: '2026-12-20T10:00:00Z', status: 'Active' }),
]

describe('useMeDashboard', () => {
  it('merges dueSoon across sections, sorted ascending by date', () => {
    const { agenda } = useMeDashboard(ref(overview), ref([]))
    expect(agenda.value.map(a => a.id)).toEqual(['c1', 't1', 'p1'])
    expect(agenda.value[0]).toMatchObject({ kind: 'campaign', label: 'Qurban 2027', to: '/campaigns/c1' })
    expect(agenda.value[1]).toMatchObject({ kind: 'task', label: 'Fix contacts', to: '/tasks?task=t1' })
  })

  it('links a project agenda row to its page', () => {
    const { agenda } = useMeDashboard(ref(overview), ref([]))
    expect(agenda.value[2]).toMatchObject({ kind: 'project', to: '/projects/p1' })
  })

  it('builds the pin map from the CALENDAR items, a dot per kind, overdue if any is', () => {
    const { pinMap } = useMeDashboard(ref(overview), ref(calendar))
    expect(pinMap.value['2026-12-09']).toEqual({
      count: 3,
      dots: [{ kind: 'task', overdue: true }, { kind: 'project', overdue: false }],
    })
    expect(pinMap.value['2026-12-20']).toEqual({ count: 1, dots: [{ kind: 'campaign', overdue: false }] })
    // overview.dueSoon no longer feeds the calendar
    expect(pinMap.value['2026-08-15']).toBeUndefined()
  })

  it('buckets calendar rows by day in server order, each linking to its own screen', () => {
    const { calendarByDay } = useMeDashboard(ref(overview), ref(calendar))
    expect(calendarByDay.value['2026-12-09']).toEqual([
      { id: 'ct1', kind: 'task', label: 'Late call', date: '2026-12-09T08:00:00Z', status: 'Pending', to: '/tasks?task=ct1', isOverdue: true, priority: 'High', isPaused: null },
      { id: 'cp1', kind: 'project', label: 'Wells', date: '2026-12-09T13:00:00Z', status: 'Active', to: '/projects/cp1', isOverdue: false, priority: null, isPaused: true },
      { id: 'ct2', kind: 'task', label: 'Send deck', date: '2026-12-09T15:00:00Z', status: 'Pending', to: '/tasks?task=ct2', isOverdue: false, priority: 'Low', isPaused: null },
    ])
    expect(calendarByDay.value['2026-12-20']?.[0]?.to).toBe('/campaigns/cc1')
  })

  it('lists only non-zero attention items with the right tone', () => {
    const { attention } = useMeDashboard(ref(overview), ref([]))
    expect(attention.value).toEqual([
      { kind: 'task', count: 1, label: '1 task overdue', tone: 'danger', to: '/tasks' },
      { kind: 'project', count: 1, label: '1 project delayed', tone: 'warn', to: '/projects' },
    ])
  })

  it('is empty and safe when overview is null', () => {
    const { agenda, pinMap, calendarByDay, attention, dueToday, overdueTasks } = useMeDashboard(ref(null), ref([]))
    expect(agenda.value).toEqual([])
    expect(pinMap.value).toEqual({})
    expect(calendarByDay.value).toEqual({})
    expect(attention.value).toEqual([])
    expect(dueToday.value).toEqual([])
    expect(overdueTasks.value).toEqual([])
  })

  it('maps tasks.overdueItems to overdueTasks rows', () => {
    const { overdueTasks } = useMeDashboard(ref(overview), ref([]))
    expect(overdueTasks.value).toEqual([
      { id: 'o1', title: 'Late A', dueAt: '2026-08-10T09:00:00Z', priority: 'High', status: 'Pending', to: '/tasks?task=o1' },
    ])
  })

  /**
   * `dueToday` must equal TODAY, so its fixture is built from the real
   * `new Date()` at test-run time rather than a hardcoded 2026 date — a
   * hardcoded date would only pass on that one calendar day. The mocked
   * `toIsoDate` above compares by UTC day (`toISOString().slice(0, 10)`), so
   * both the "today" and "not today" rows are anchored to UTC-midday
   * timestamps to stay clear of any date-line ambiguity.
   */
  it('narrows tasks.dueSoon to rows due today, preserving priority', () => {
    const now = new Date()
    const todayDueAt = new Date(Date.UTC(now.getUTCFullYear(), now.getUTCMonth(), now.getUTCDate(), 9, 0, 0)).toISOString()
    const laterDay = new Date(now)
    laterDay.setUTCDate(laterDay.getUTCDate() + 3)
    const laterDueAt = new Date(Date.UTC(laterDay.getUTCFullYear(), laterDay.getUTCMonth(), laterDay.getUTCDate(), 9, 0, 0)).toISOString()

    const todayOverview: MeOverview = {
      ...overview,
      tasks: {
        ...overview.tasks,
        dueSoon: [
          { id: 't-today', title: 'Call partner', dueAt: todayDueAt, priority: 'Urgent', status: 'InProgress' },
          { id: 't-later', title: 'Later task', dueAt: laterDueAt, priority: 'Low', status: 'Pending' },
        ],
      },
    }

    const { dueToday } = useMeDashboard(ref(todayOverview), ref([]))
    expect(dueToday.value).toEqual([
      { id: 't-today', title: 'Call partner', dueAt: todayDueAt, priority: 'Urgent', status: 'InProgress', to: '/tasks?task=t-today' },
    ])
  })

  it('pluralizes the noun when a count is greater than one', () => {
    const multi: MeOverview = {
      ...overview,
      tasks: { ...overview.tasks, overdue: 2, blocked: 2 },
      projects: { ...overview.projects, delayed: 2 },
      campaigns: { ...overview.campaigns, delayed: 2 },
    }
    const { attention } = useMeDashboard(ref(multi), ref([]))
    expect(attention.value).toEqual([
      { kind: 'task', count: 2, label: '2 tasks overdue', tone: 'danger', to: '/tasks' },
      { kind: 'task', count: 2, label: '2 tasks blocked', tone: 'warn', to: '/tasks' },
      { kind: 'project', count: 2, label: '2 projects delayed', tone: 'warn', to: '/projects' },
      { kind: 'campaign', count: 2, label: '2 campaigns delayed', tone: 'warn', to: '/campaigns' },
    ])
  })
})
