/**
 * The page mounts `useMeOverviewStore`, so it is mocked with `vi.mock` (not
 * `vi.stubGlobal`) — matching `useMeOverviewStore.test.ts`'s own convention.
 * `useAppFormatters` and `useModules` are Nuxt auto-imports, but in this
 * Vitest environment (`@nuxt/test-utils/config`) the auto-import transform
 * rewrites the bare call into a real import from the composable's module —
 * `vi.stubGlobal` never gets a look-in (same finding as `useMeDashboard.test.ts`
 * and `MeRecentActivity.test.ts`). `vi.mock` on the real module path is what
 * actually intercepts it. `definePageMeta` is a compiler macro with no runtime
 * module of its own, so it needs `mockNuxtImport` instead.
 *
 * Every widget is stubbed via `global.stubs` (matched by inferred SFC name),
 * never `global.components` — `global.components` only extends the runtime
 * resolution registry, which a statically-imported child (rewritten by
 * unplugin-vue-components at transform time) never consults.
 */
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { defineComponent, h, ref } from 'vue'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import type { MeCalendarItem } from '~~/layers/shared/types/me-calendar'

const fetchMock = vi.hoisted(() => vi.fn())
// Plain values, not `ref()` — `vi.hoisted` runs its callback before ANY
// import (including `vue`) has evaluated, so `ref` would still be in its
// temporal dead zone here. The page reads the store via plain `toRef(store,
// key)` (see index.vue), which works against a plain object exactly like it
// works against Pinia's reactive-wrapped store, so no ref is needed on this
// side either — each `mountPage()` call below sets `state.*` before
// invoking the factory, which is all `toRef`'s live property read needs.
const state = vi.hoisted(() => ({
  overview: null as any,
  loading: false,
  error: null as string | null,
}))

vi.mock('~~/layers/dashboard/stores/useMeOverviewStore', () => ({
  useMeOverviewStore: () => ({ ...state, fetch: fetchMock }),
}))

// The calendar store, as a plain double — same `toRef` reasoning as above.
const cal = vi.hoisted(() => ({
  month: new Date(2026, 11, 1),
  items: [] as MeCalendarItem[],
  loading: false,
  error: null as string | null,
  load: vi.fn(),
  prev: vi.fn(),
  next: vi.fn(),
  today: vi.fn(),
  reload: vi.fn(),
}))
vi.mock('~~/layers/dashboard/stores/useMeCalendarStore', () => ({
  useMeCalendarStore: () => cal,
}))

vi.mock('~~/layers/shared/composables/useAppFormatters', () => ({
  useAppFormatters: () => ({
    formatDateTime: () => '14/08/2026 05:47',
    formatDate: (x: string) => x.slice(0, 10),
    toIsoDate: (d: Date) => d.toISOString().slice(0, 10),
    timeAgo: () => '2h ago',
  }),
}))

// One Operations tile and one System tile — enough to assert the Explore
// card excludes System (Team management / Settings) from the personal
// dashboard, per `useModules.ts`'s own "kept off the dashboard hub" rule.
vi.mock('~~/layers/dashboard/composables/useModules', () => ({
  useModules: () => ({
    tiles: ref([
      { key: 'partners', label: 'Partners', icon: 'i-lucide-building-2', to: '/partners' },
      { key: 'team', label: 'Team management', icon: 'i-lucide-users', to: '/team', section: 'System' },
    ]),
  }),
}))

mockNuxtImport('definePageMeta', () => () => {})

const access = vi.hoisted(() => ({ granted: new Set<string>(), id: 'u-me' as string | null }))
mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: (key: string) => access.granted.has(key),
  id: { value: access.id },
  displayName: { value: 'Ana Silva' },
}))

// Forwards EVERY slot, not just `default` — `AppEmptyState`'s retry button
// lives in its named `#action` slot (see index.vue's error branch), and a
// stub that only forwards `default` would silently drop it, leaving nothing
// for the retry-click assertion below to find.
const stub = (name: string) =>
  defineComponent({
    name,
    setup: (_, { slots }) =>
      () => h('div', { class: name }, Object.values(slots).flatMap((slot) => slot?.() ?? [])),
  })

// Carries `tone` onto the stub so the error branch can be told apart from an
// empty statement, which is the same component in a neutral tone.
const LedgerStatement = defineComponent({
  name: 'LedgerStatement',
  props: { tone: { type: String, default: 'neutral' } },
  setup: (p, { slots }) =>
    () => h('div', { 'class': 'LedgerStatement', 'data-tone': p.tone }, Object.values(slots).flatMap((slot) => slot?.() ?? [])),
})

/** The calendar, reduced to its props and one button per event it emits. */
const MeCalendarStub = defineComponent({
  name: 'MeCalendar',
  props: { pinMap: Object, month: Date, selectedDay: String, loading: Boolean, error: String },
  emits: ['select', 'prev', 'next', 'today', 'retry'],
  setup: (p, { emit }) => () => h('div', { 'class': 'MeCalendar', 'data-selected': p.selectedDay ?? '' }, [
    h('button', { 'data-test': 'pick-9', 'onClick': () => emit('select', '2026-12-09') }),
    h('button', { 'data-test': 'pick-10', 'onClick': () => emit('select', '2026-12-10') }),
    h('button', { 'data-test': 'pick-past', 'onClick': () => emit('select', '2026-11-20') }),
    ...(['prev', 'next', 'today', 'retry'] as const).map((e) => h('button', { 'data-test': `cal-${e}`, 'onClick': () => emit(e) })),
  ]),
})

const AppStatusChip = defineComponent({
  name: 'AppStatusChip',
  props: { label: String, tone: String },
  setup: (p) => () => h('span', { 'class': 'AppStatusChip', 'data-tone': p.tone }, p.label),
})

/** The create modal, reduced to the props the page drives and its `created` emit. */
const TaskCreateModalStub = defineComponent({
  name: 'TaskCreateModal',
  props: { visible: Boolean, defaultDueAt: Date, defaultAssignee: Object },
  emits: ['created', 'update:visible'],
  setup: (p, { emit }) => () => h('div', { 'class': 'TaskCreateModal', 'data-visible': String(p.visible) }, [
    h('button', { 'data-test': 'modal-created', 'onClick': () => emit('created', { id: 'new' }) }),
  ]),
})

const NuxtLink = defineComponent({
  props: { to: { type: String, default: '' } },
  setup: (p, { slots }) => () => h('a', { href: p.to }, slots.default?.()),
})

import DashboardPage from '~~/layers/dashboard/pages/index.vue'

function mountPage() {
  return mount(DashboardPage, {
    global: {
      stubs: {
        MeAttentionBand: stub('MeAttentionBand'),
        MeOverdue: stub('MeOverdue'),
        MeDueToday: stub('MeDueToday'),
        MeDueSoonList: stub('MeDueSoonList'),
        MeCalendar: MeCalendarStub,
        AppStatusChip,
        TaskCreateModal: TaskCreateModalStub,
        MeKpiTiles: stub('MeKpiTiles'),
        MeRecentActivity: stub('MeRecentActivity'),
        AppCard: stub('AppCard'),
        AppEmptyState: stub('AppEmptyState'),
        LedgerStatement,
        AppPageHeader: stub('AppPageHeader'),
        USkeleton: stub('USkeleton'),
        UButton: stub('UButton'),
        NuxtLink,
      },
    },
  })
}

const OVERVIEW = {
  generatedAt: 'x',
  tasks: { open: 4, overdue: 1, blocked: 0, dueSoonCount: 0, dueSoon: [], overdueItems: [] },
  projects: { total: 2, active: 2, delayed: 1, dueSoonCount: 0, dueSoon: [] },
  campaigns: { total: 2, active: 2, delayed: 0, dueSoonCount: 0, dueSoon: [] },
}

const calItem = (o: Partial<MeCalendarItem>): MeCalendarItem => ({
  kind: 'task', id: '', title: '', date: '',
  dateKind: 'due', status: 'Pending', isOverdue: false, priority: null, isBlocked: null, isPaused: null, ...o,
})

describe('dashboard page', () => {
  beforeEach(() => {
    fetchMock.mockReset()
    state.overview = null
    state.loading = false
    state.error = null
    cal.items = []
    cal.error = null
    access.granted = new Set(['srm:tasks.manage'])
    access.id = 'u-me'
    vi.useRealTimers()
    for (const fn of [cal.load, cal.prev, cal.next, cal.today, cal.reload]) fn.mockReset()
  })

  it('fetches on mount', () => {
    mountPage()
    expect(fetchMock).toHaveBeenCalled()
  })

  it('renders the widgets once loaded', async () => {
    state.overview = {
      generatedAt: 'x',
      tasks: { open: 4, overdue: 1, blocked: 0, dueSoonCount: 0, dueSoon: [], overdueItems: [] },
      projects: { total: 2, active: 2, delayed: 1, dueSoonCount: 0, dueSoon: [] },
      campaigns: { total: 2, active: 2, delayed: 0, dueSoonCount: 0, dueSoon: [] },
    }
    const w = mountPage()
    await flushPromises()
    expect(w.find('.MeAttentionBand').exists()).toBe(true)
    expect(w.find('.MeOverdue').exists()).toBe(true)
    expect(w.find('.MeDueToday').exists()).toBe(true)
    expect(w.find('.MeDueSoonList').exists()).toBe(true)
    expect(w.find('.MeCalendar').exists()).toBe(true)
    expect(w.find('.MeKpiTiles').exists()).toBe(true)
    expect(w.find('.MeRecentActivity').exists()).toBe(true)

    // Explore card: the Operations tile shows, the System tile (Team
    // management / Settings) does not — kept off the dashboard hub.
    expect(w.find('a[href="/partners"]').exists()).toBe(true)
    expect(w.find('a[href="/team"]').exists()).toBe(false)
    expect(w.text()).not.toContain('Team management')
  })

  it('shows a skeleton (not the loaded grid) while there is nothing to show yet', () => {
    const w = mountPage()
    expect(w.find('.MeAttentionBand').exists()).toBe(false)
    expect(w.find('.USkeleton').exists()).toBe(true)
  })

  it('shows a failed statement with a retry button that re-calls fetch', async () => {
    state.error = 'boom'
    const w = mountPage()
    await flushPromises()
    // A failed read is an alert statement, never the empty state's shape.
    expect(w.find('.LedgerStatement[data-tone="alert"]').exists()).toBe(true)
    expect(w.find('.AppEmptyState').exists()).toBe(false)
    expect(w.find('.MeAttentionBand').exists()).toBe(false)

    fetchMock.mockReset()
    await w.find('.UButton').trigger('click')
    expect(fetchMock).toHaveBeenCalledTimes(1)
  })

  it('loads the current calendar month on mount, beside the overview', () => {
    mountPage()
    expect(cal.load).toHaveBeenCalledTimes(1)
    const month = cal.load.mock.calls[0]![0] as Date
    const now = new Date()
    expect([month.getFullYear(), month.getMonth()]).toEqual([now.getFullYear(), now.getMonth()])
  })

  it('pages the calendar and closes the day panel on a month change', async () => {
    state.overview = OVERVIEW
    const w = mountPage()
    await w.find('[data-test="pick-9"]').trigger('click')
    expect(w.find('.MeCalendar').attributes('data-selected')).toBe('2026-12-09')

    await w.find('[data-test="cal-next"]').trigger('click')
    expect(cal.next).toHaveBeenCalledTimes(1)
    expect(w.find('.MeCalendar').attributes('data-selected')).toBe('')

    await w.find('[data-test="cal-prev"]').trigger('click')
    await w.find('[data-test="cal-today"]').trigger('click')
    await w.find('[data-test="cal-retry"]').trigger('click')
    expect(cal.prev).toHaveBeenCalledTimes(1)
    expect(cal.today).toHaveBeenCalledTimes(1)
    expect(cal.reload).toHaveBeenCalledTimes(1)
  })

  it('lists the selected day\'s calendar items, linked per kind, with priority and flags', async () => {
    state.overview = OVERVIEW
    cal.items = [
      calItem({ kind: 'task', id: 't1', title: 'Late call', date: '2026-12-09T08:00:00Z', isOverdue: true, priority: 'High', isBlocked: false }),
      calItem({ kind: 'project', id: 'p1', title: 'Wells', date: '2026-12-09T13:00:00Z', dateKind: 'end', status: 'Active', isOverdue: true, isPaused: true }),
      calItem({ kind: 'campaign', id: 'c1', title: 'Winter', date: '2026-12-09T15:00:00Z', dateKind: 'end', status: 'Active' }),
      calItem({ kind: 'task', id: 't2', title: 'Other day', date: '2026-12-10T08:00:00Z' }),
    ]
    const w = mountPage()
    await w.find('[data-test="pick-9"]').trigger('click')

    const rows = w.findAll('[data-test="day-row"]')
    expect(rows.map((r) => r.find('a').attributes('href'))).toEqual(['/tasks?task=t1', '/projects/p1', '/campaigns/c1'])
    expect(rows[0]!.text()).toContain('High')
    expect(rows[0]!.text()).toContain('Overdue')
    expect(rows[1]!.text()).toContain('Delayed')
    expect(rows[1]!.text()).toContain('Paused')
    expect(rows[2]!.text()).not.toContain('Delayed')
  })

  it('says so when the selected day holds nothing', async () => {
    state.overview = OVERVIEW
    const w = mountPage()
    await w.find('[data-test="pick-10"]').trigger('click')
    expect(w.find('[data-test="day-row"]').exists()).toBe(false)
    expect(w.find('.AppEmptyState').exists()).toBe(true)
    expect(w.html()).toContain('Nothing due on this day')
  })

  describe('New task on this day', () => {
    beforeEach(() => {
      vi.useFakeTimers({ toFake: ['Date'] })
      vi.setSystemTime(new Date(2026, 11, 3, 10, 0)) // 3 Dec 2026, local
      state.overview = OVERVIEW
    })

    const createButton = (w: ReturnType<typeof mountPage>) => w.find('[data-test="day-create"]')

    it('is offered on a future day to a caller who manages tasks', async () => {
      const w = mountPage()
      await w.find('[data-test="pick-9"]').trigger('click')
      expect(createButton(w).exists()).toBe(true)
    })

    it('is not offered on a past day', async () => {
      const w = mountPage()
      await w.find('[data-test="pick-past"]').trigger('click')
      expect(createButton(w).exists()).toBe(false)
    })

    it('is not offered without srm:tasks.manage', async () => {
      access.granted = new Set()
      const w = mountPage()
      await w.find('[data-test="pick-9"]').trigger('click')
      expect(createButton(w).exists()).toBe(false)
    })

    it('mounts the modal once at page level, outside the day panel', () => {
      const w = mountPage()
      expect(w.findAll('.TaskCreateModal')).toHaveLength(1)
      expect(w.find('.TaskCreateModal').attributes('data-visible')).toBe('false')
    })

    it('opens the modal preset to 17:00 that day, assigned to the caller', async () => {
      const w = mountPage()
      await w.find('[data-test="pick-9"]').trigger('click')
      await createButton(w).trigger('click')

      const modal = w.findComponent(TaskCreateModalStub)
      expect(modal.props('visible')).toBe(true)
      expect(modal.props('defaultDueAt')).toEqual(new Date(2026, 11, 9, 17, 0))
      expect(modal.props('defaultAssignee')).toEqual({ id: 'u-me', name: 'Ana Silva' })
    })

    it('presets no assignee when the caller has no local account', async () => {
      access.id = null
      const w = mountPage()
      await w.find('[data-test="pick-9"]').trigger('click')
      await createButton(w).trigger('click')
      expect(w.findComponent(TaskCreateModalStub).props('defaultAssignee')).toBeUndefined()
    })

    it('on created, reloads the month and the overview, keeping the day open', async () => {
      const w = mountPage()
      await w.find('[data-test="pick-9"]').trigger('click')
      await createButton(w).trigger('click')
      fetchMock.mockClear()

      await w.find('[data-test="modal-created"]').trigger('click')

      expect(cal.reload).toHaveBeenCalledTimes(1)
      expect(fetchMock).toHaveBeenCalledTimes(1)
      expect(w.find('.MeCalendar').attributes('data-selected')).toBe('2026-12-09')
    })
  })
})
