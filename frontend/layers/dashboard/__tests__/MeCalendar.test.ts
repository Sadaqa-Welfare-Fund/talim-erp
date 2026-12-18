import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import { defineComponent, h } from 'vue'
import MeCalendar from '~~/layers/dashboard/components/MeCalendar.vue'
import type { CalendarDay } from '~~/layers/dashboard/composables/useMeDashboard'

/**
 * `AppCard` is mounted for real (a stateless wrapper). `UButton` is stubbed to
 * a plain button carrying its aria-label and label, so the header's nav
 * controls can be found and clicked without booting Nuxt UI.
 */
const UButton = defineComponent({
  name: 'UButton',
  props: { label: String, icon: String },
  emits: ['click'],
  setup: (p, { attrs, emit, slots }) => () =>
    h('button', { ...attrs, type: 'button', onClick: () => emit('click') }, slots.default?.() ?? p.label),
})

const AUG: Record<string, CalendarDay> = {
  '2026-08-14': { count: 1, dots: [{ kind: 'campaign', overdue: false }] },
  '2026-08-15': { count: 3, dots: [{ kind: 'task', overdue: true }, { kind: 'project', overdue: false }] },
}

function mountCal(props: Partial<{ month: Date; pinMap: Record<string, CalendarDay>; selectedDay: string | null; loading: boolean; error: string | null }> = {}) {
  return mount(MeCalendar, {
    props: { month: new Date(2026, 7, 1), pinMap: AUG, ...props },
    global: { stubs: { UButton } },
  })
}

/** Today's ISO day by the LOCAL calendar — the component's own rule. */
function todayIso(): string {
  const now = new Date()
  return `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`
}

describe('MeCalendar grid', () => {
  it('renders 31 day buttons for August 2026', () => {
    const days = mountCal().findAll('[data-day]')
    expect(days).toHaveLength(31)
    expect(days.every((d) => d.element.tagName === 'BUTTON')).toBe(true)
  })

  it('renders the leading blank cells as hidden divs, not buttons', () => {
    // 1 Aug 2026 is a Saturday: five blanks before it in a Monday-first week.
    const lead = mountCal().findAll('[data-lead]')
    expect(lead).toHaveLength(5)
    expect(lead.every((c) => c.element.tagName === 'DIV' && c.attributes('aria-hidden') === 'true')).toBe(true)
  })

  it('marks pinned days with a dot per kind, overdue ones in the alert tone', () => {
    const w = mountCal()
    expect(w.find('[data-day="2026-08-14"]').findAll('.cal-dot')).toHaveLength(1)
    const dots = w.find('[data-day="2026-08-15"]').findAll('.cal-dot')
    expect(dots).toHaveLength(2)
    expect(dots[0]!.classes()).toContain('ledger-bar-alert')
    expect(dots[1]!.classes()).not.toContain('ledger-bar-alert')
  })

  it('emits select for an EMPTY day too', async () => {
    const w = mountCal()
    await w.find('[data-day="2026-08-01"]').trigger('click')
    expect(w.emitted('select')?.[0]).toEqual(['2026-08-01'])
  })

  it('emits select with the ISO day for a pinned day', async () => {
    const w = mountCal()
    await w.find('[data-day="2026-08-15"]').trigger('click')
    expect(w.emitted('select')?.[0]).toEqual(['2026-08-15'])
  })
})

describe('MeCalendar accessibility', () => {
  it('names each day with its full date and item count', () => {
    const w = mountCal()
    expect(w.find('[data-day="2026-08-15"]').attributes('aria-label')).toBe('Saturday, 15 August 2026, 3 items')
    expect(w.find('[data-day="2026-08-14"]').attributes('aria-label')).toBe('Friday, 14 August 2026, 1 item')
    expect(w.find('[data-day="2026-08-01"]').attributes('aria-label')).toBe('Saturday, 1 August 2026, no items')
  })

  it('marks today with aria-current="date", whatever the machine date is', () => {
    const now = new Date()
    const w = mountCal({ month: new Date(now.getFullYear(), now.getMonth(), 1), pinMap: {} })
    const today = w.find(`[data-day="${todayIso()}"]`)
    expect(today.attributes('aria-current')).toBe('date')
    expect(today.classes()).toContain('is-today')
    expect(w.findAll('[aria-current="date"]')).toHaveLength(1)
  })

  it('marks the selected day with aria-pressed', () => {
    const w = mountCal({ selectedDay: '2026-08-15' })
    expect(w.find('[data-day="2026-08-15"]').attributes('aria-pressed')).toBe('true')
    expect(w.find('[data-day="2026-08-14"]').attributes('aria-pressed')).toBe('false')
  })

  it('announces the month label politely', () => {
    const label = mountCal().find('[data-test="cal-month"]')
    expect(label.text()).toBe('August 2026')
    expect(label.attributes('aria-live')).toBe('polite')
  })

  it('marks the grid busy while loading', () => {
    expect(mountCal({ loading: true }).find('[data-test="cal-grid"]').attributes('aria-busy')).toBe('true')
    expect(mountCal().find('[data-test="cal-grid"]').attributes('aria-busy')).toBe('false')
  })
})

describe('MeCalendar header', () => {
  it('emits prev / today / next from its own nav', async () => {
    const w = mountCal()
    await w.find('[aria-label="Previous month"]').trigger('click')
    await w.find('[data-test="cal-today"]').trigger('click')
    await w.find('[aria-label="Next month"]').trigger('click')
    expect(w.emitted('prev')).toHaveLength(1)
    expect(w.emitted('today')).toHaveLength(1)
    expect(w.emitted('next')).toHaveLength(1)
  })
})

describe('MeCalendar error state', () => {
  it('shows a failure line with Retry instead of an empty-looking month', async () => {
    const w = mountCal({ error: 'boom', pinMap: {} })
    expect(w.find('[data-test="cal-grid"]').exists()).toBe(false)
    expect(w.find('[data-test="cal-error"]').text()).toContain('could not be loaded')

    await w.find('[data-test="cal-retry"]').trigger('click')
    expect(w.emitted('retry')).toHaveLength(1)
  })
})
