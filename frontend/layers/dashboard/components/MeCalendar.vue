<script setup lang="ts">
/**
 * MeCalendar — one month of the caller's own items, a coloured dot per kind on
 * each day (alert-toned when one of them is overdue or delayed).
 *
 * The component pages nothing itself: its header emits `prev` / `today` /
 * `next` and the page drives `useMeCalendarStore`. It renders its OWN header
 * because `AppCard` has no header-actions slot.
 *
 * EVERY day of the month is a button, empty ones included — a day click opens
 * the page's day panel, which is also where a task is created for that day.
 * The leading blanks before the 1st are inert `div`s, hidden from AT.
 *
 * A failed load replaces the grid with a failure line and Retry: an empty grid
 * would read as "nothing mine this month", which is a different claim.
 */
import { entityDot } from '~~/layers/shared/theme/tokens'
import type { CalendarDay } from '~~/layers/dashboard/composables/useMeDashboard'

const props = withDefaults(defineProps<{
  pinMap: Record<string, CalendarDay>
  /** Any date inside the month to show. */
  month?: Date
  /** ISO day (`YYYY-MM-DD`) the page's day panel has open. */
  selectedDay?: string | null
  loading?: boolean
  error?: string | null
}>(), {
  month: () => new Date(),
  selectedDay: null,
  loading: false,
  error: null,
})
const emit = defineEmits<{
  select: [iso: string]
  prev: []
  next: []
  today: []
  retry: []
}>()

const dow = ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun']

function iso(y: number, m: number, d: number): string {
  return `${y}-${String(m + 1).padStart(2, '0')}-${String(d).padStart(2, '0')}`
}

interface DayCell {
  isoDay: string
  day: number
  pins?: CalendarDay
  today: boolean
  label: string
}

function countLabel(n: number): string {
  if (!n) return 'no items'
  return `${n} item${n === 1 ? '' : 's'}`
}

/** "Saturday, 15 August 2026, 3 items" — built by hand so no locale reorders it. */
function dayLabel(date: Date, count: number): string {
  const weekday = date.toLocaleDateString('en', { weekday: 'long' })
  const monthName = date.toLocaleDateString('en', { month: 'long' })
  return `${weekday}, ${date.getDate()} ${monthName} ${date.getFullYear()}, ${countLabel(count)}`
}

const grid = computed(() => {
  const y = props.month.getFullYear()
  const m = props.month.getMonth()
  const lead = (new Date(y, m, 1).getDay() + 6) % 7 // Monday-first
  const days = new Date(y, m + 1, 0).getDate()
  const now = new Date()
  const todayIso = iso(now.getFullYear(), now.getMonth(), now.getDate())
  const cells: DayCell[] = []
  for (let d = 1; d <= days; d++) {
    const isoDay = iso(y, m, d)
    const pins = props.pinMap[isoDay]
    cells.push({ isoDay, day: d, pins, today: isoDay === todayIso, label: dayLabel(new Date(y, m, d), pins?.count ?? 0) })
  }
  return { lead, cells }
})

const monthLabel = computed(() =>
  props.month.toLocaleDateString('en', { month: 'long', year: 'numeric' }),
)
</script>

<template>
  <AppCard>
    <header class="mb-3 flex items-center justify-between gap-3">
      <h3
        data-test="cal-month"
        aria-live="polite"
        class="flex items-center gap-2 text-2xs font-semibold uppercase tracking-widest text-surface-400"
      >
        <UIcon name="i-lucide-calendar" class="text-sm text-primary-500 dark:text-primary-400" />
        {{ monthLabel }}
      </h3>
      <div class="flex items-center gap-1">
        <UButton
          icon="i-lucide-chevron-left"
          aria-label="Previous month"
          color="neutral"
          variant="ghost"
          size="xs"
          @click="emit('prev')"
        />
        <UButton
          data-test="cal-today"
          label="Today"
          color="neutral"
          variant="ghost"
          size="xs"
          @click="emit('today')"
        />
        <UButton
          icon="i-lucide-chevron-right"
          aria-label="Next month"
          color="neutral"
          variant="ghost"
          size="xs"
          @click="emit('next')"
        />
      </div>
    </header>

    <div
      v-if="props.error"
      data-test="cal-error"
      role="alert"
      class="flex items-center justify-between gap-3 border-l-2 border-[var(--ledger-alert)] py-2 pl-3 text-sm text-surface-600 dark:text-surface-300"
    >
      <span>This month could not be loaded.</span>
      <UButton data-test="cal-retry" label="Retry" color="neutral" variant="outline" size="xs" @click="emit('retry')" />
    </div>

    <div
      v-else
      data-test="cal-grid"
      :aria-busy="props.loading ? 'true' : 'false'"
      class="grid grid-cols-7 gap-1 text-center transition-opacity"
      :class="props.loading ? 'opacity-50' : ''"
    >
      <div
        v-for="d in dow"
        :key="d"
        aria-hidden="true"
        class="py-1 text-2xs font-medium tracking-wide text-surface-400 dark:text-surface-500"
      >
        {{ d }}
      </div>
      <div v-for="i in grid.lead" :key="`lead-${i}`" data-lead aria-hidden="true" />
      <button
        v-for="cell in grid.cells"
        :key="cell.isoDay"
        type="button"
        :data-day="cell.isoDay"
        :aria-label="cell.label"
        :aria-current="cell.today ? 'date' : undefined"
        :aria-pressed="cell.isoDay === props.selectedDay ? 'true' : 'false'"
        class="flex aspect-square cursor-pointer flex-col items-center justify-center gap-0.5 text-xs transition-colors hover:bg-surface-100 dark:hover:bg-surface-700/60"
        :class="[
          cell.today
            ? 'is-today bg-primary-100 font-semibold text-primary-700 dark:bg-primary-900/40 dark:text-primary-300'
            : 'text-surface-600 dark:text-surface-300',
          cell.isoDay === props.selectedDay ? 'ring-1 ring-primary-500 ring-inset' : '',
        ]"
        @click="emit('select', cell.isoDay)"
      >
        <span>{{ cell.day }}</span>
        <span v-if="cell.pins?.dots.length" class="flex gap-0.5">
          <span
            v-for="dot in cell.pins.dots"
            :key="dot.kind"
            class="cal-dot size-1.5 rounded-full ledger-round"
            :class="dot.overdue ? 'ledger-bar-alert' : entityDot[dot.kind]"
          />
        </span>
      </button>
    </div>
  </AppCard>
</template>
