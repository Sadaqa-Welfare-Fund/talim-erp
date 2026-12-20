/**
 * `useAppFormatters` is a Nuxt auto-import, but in this Vitest environment
 * (`@nuxt/test-utils/config`) the auto-import transform rewrites the bare
 * call into a real import from the composable's module — so `vi.stubGlobal`
 * never gets a look-in; the component holds a direct reference to the real
 * `formatDate`. `vi.mock` on the real module path is what actually
 * intercepts it — same pattern as `MeDueToday.test.ts`.
 */
import { describe, expect, it, vi } from 'vitest'
import { mount } from '@vue/test-utils'
import { defineComponent, h } from 'vue'

vi.mock('~~/layers/shared/composables/useAppFormatters', () => ({
  useAppFormatters: () => ({ formatDate: () => '10/08/2026' }),
}))

import MeOverdue from '~~/layers/dashboard/components/MeOverdue.vue'
import type { DueTodayTask } from '~~/layers/dashboard/composables/useMeDashboard'

const NuxtLink = defineComponent({ props: { to: { type: String, default: '' } }, setup: (p, { slots }) => () => h('a', { href: p.to }, slots.default?.()) })
const AppCard = defineComponent({ setup: (_, { slots }) => () => h('div', { class: 'card' }, Object.values(slots).flatMap((s) => s?.() ?? [])) })
const AppStatusChip = defineComponent({ props: { label: String, tone: String }, setup: (p) => () => h('span', { class: `chip ${p.tone}` }, p.label) })
const AppEmptyState = defineComponent({ props: { title: String }, setup: (p) => () => h('div', { class: 'empty' }, p.title) })

/**
 * `AppCard`/`AppStatusChip`/`AppEmptyState`/`NuxtLink` go in `stubs`, not
 * `global.components` — the auto-import transform already rewrote the
 * template's tags into static imports of the real components, so
 * `global.components` (which only extends runtime resolution) never gets a
 * look-in; `global.stubs` matches by inferred SFC name and intercepts
 * regardless — same reasoning documented in `MeAttentionBand.test.ts` /
 * `MeDueToday.test.ts`.
 */
function mountWidget(items: DueTodayTask[]) {
  return mount(MeOverdue, { props: { items }, global: { stubs: { NuxtLink, AppCard, AppStatusChip, AppEmptyState } } })
}

describe('MeOverdue', () => {
  it('renders the card with an empty state when there are no overdue tasks', () => {
    const w = mountWidget([])
    expect(w.find('.card').exists()).toBe(true)
    expect(w.text()).toContain('Overdue')
    expect(w.text()).toContain('· 0')
    expect(w.find('.empty').exists()).toBe(true)
    expect(w.text()).toContain('No overdue tasks')
  })

  it('renders a row per overdue task with title, priority tone, due date and link', () => {
    const w = mountWidget([
      { id: 't1', title: 'Call partner', dueAt: '2026-08-10T09:00:00Z', priority: 'Urgent', status: 'InProgress', to: '/tasks?task=t1' },
      { id: 't2', title: 'Send report', dueAt: '2026-08-09T14:30:00Z', priority: 'Low', status: 'Pending', to: '/tasks?task=t2' },
    ])

    expect(w.text()).toContain('Overdue')
    expect(w.text()).toContain('· 2')

    expect(w.text()).toContain('Call partner')
    expect(w.text()).toContain('Send report')

    const chips = w.findAll('.chip')
    expect(chips).toHaveLength(2)
    expect(chips[0]!.text()).toBe('Urgent')
    expect(chips[0]!.classes()).toContain('danger')
    expect(chips[1]!.text()).toBe('Low')
    expect(chips[1]!.classes()).toContain('neutral')

    // Date comes from the mocked formatDate, proving the mock intercepted.
    expect(w.text()).toContain('10/08/2026')

    expect(w.findAll('a').map((a) => a.attributes('href'))).toEqual(['/tasks?task=t1', '/tasks?task=t2'])
    expect(w.find('.empty').exists()).toBe(false)
  })
})
