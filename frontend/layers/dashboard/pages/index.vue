<script setup lang="ts">
/**
 * The SRM home — action-first, one caller at a time.
 *
 * REPLACES the composite portfolio view (KPI row + funnels + rings drawn from
 * every module the caller could read). That view answered "how is the
 * organisation doing" — a question worth asking, but not on login, and not
 * every day. This answers a narrower one: "what does MY day look like, and
 * what needs me right now" — the caller's own overdue/blocked work, what's due
 * this week, and a calendar to place it in. The portfolio's charts
 * (StatusFunnel, CompositionRing, ReadinessRail, RankedBars) stay in the
 * codebase; nothing here draws them, because none of what they chart is
 * personal to a caller.
 *
 * TWO REQUESTS, both scoped to the caller server-side: `useMeOverviewStore`
 * (KPIs, due-soon, overdue, attention) and `useMeCalendarStore` (one month of
 * the caller's items, paged on its own so a month change never touches the
 * cards). `useMeDashboard` folds both into the shapes the widgets draw.
 */
import AppFailedState from '~~/layers/shared/components/AppFailedState.vue'
import { useMeOverviewStore } from '~~/layers/dashboard/stores/useMeOverviewStore'
import { useMeCalendarStore } from '~~/layers/dashboard/stores/useMeCalendarStore'
import { priorityTone, useMeDashboard } from '~~/layers/dashboard/composables/useMeDashboard'
import type { CalendarRow } from '~~/layers/dashboard/composables/useMeDashboard'
import { entityDot } from '~~/layers/shared/theme/tokens'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import type { UserRef } from '~~/layers/identity/types/access'
import { canCreateOn, presetDueAt } from '~~/layers/dashboard/utils/day-preset'

definePageMeta({
  layout: 'dashboard',
  // Opt in to the topbar's per-caller "Hello, {name}" heading (see
  // `AppTopbar.vue`) instead of a static `meta.title` — this page has no
  // fixed title of its own.
  greeting: true,
})

const store = useMeOverviewStore()
// Plain `toRef` rather than `storeToRefs`: it reads `store[key]` live either
// way, so it works the same whether `store` is Pinia's reactive-wrapped
// instance (production) or a plain test double (see `dashboard-page.test.ts`).
const overview = toRef(store, 'overview')
const error = toRef(store, 'error')
const calendar = useMeCalendarStore()
const calendarItems = toRef(calendar, 'items')
const { formatDateTime, formatDate } = useAppFormatters()
const { tiles } = useModules()
// `System` (Team management, Settings) is kept off the dashboard hub — see
// `useModules.ts`'s own convention — so the Explore card excludes it too.
const exploreTiles = computed(() => tiles.value.filter((t) => t.section !== 'System'))

onMounted(() => {
  store.fetch()
  calendar.load(new Date())
})

const { agenda, pinMap, calendarByDay, attention, dueToday, overdueTasks } = useMeDashboard(overview, calendarItems)

/** ONE as-of instant for the whole page — see `MeOverview.generatedAt`. */
const asOf = computed(() => (overview.value ? formatDateTime(overview.value.generatedAt) : null))

// ── Calendar day panel ──────────────────────────────────────────────────────
// Every day is selectable, empty ones included. A second click on the same day
// (or the close control) collapses the panel; it is a detail, not a
// destination. A month change closes it: the day it showed is off the grid.
const selectedDay = ref<string | null>(null)

const selectedDayItems = computed<CalendarRow[]>(() =>
  selectedDay.value ? (calendarByDay.value[selectedDay.value] ?? []) : [],
)

function onSelectDay(iso: string) {
  selectedDay.value = selectedDay.value === iso ? null : iso
}

function changeMonth(go: () => unknown) {
  selectedDay.value = null
  go()
}

// ── New task on this day ────────────────────────────────────────────────────
// Today or a later day, for a caller who manages tasks. The modal is mounted
// ONCE at page level (not inside the day panel's v-if, which would unmount it
// mid-draft); the click captures the day's defaults in refs it reads.
const { hasPermission, id: myId, displayName: myName } = useMyAccess()
const canManageTasks = computed(() => hasPermission(srmPerm('tasks', 'manage')))
const canCreateOnSelected = computed(() =>
  !!selectedDay.value && canManageTasks.value && canCreateOn(selectedDay.value),
)

const createOpen = ref(false)
const createDueAt = ref<Date | undefined>(undefined)
/** The caller as the preset assignee — none if their account is not mirrored. */
const createAssignee = computed<UserRef | undefined>(() =>
  myId.value ? { id: myId.value, name: myName.value } : undefined,
)

function openCreate() {
  if (!selectedDay.value) return
  createDueAt.value = presetDueAt(selectedDay.value)
  createOpen.value = true
}

/** The new task belongs on the grid and, if due soon, in the cards. The day stays open to show it. */
function onTaskCreated() {
  calendar.reload()
  store.fetch()
}

/** Projects and campaigns run late ("Delayed"); tasks fall due ("Overdue"). */
function lateLabel(row: CalendarRow): string {
  return row.kind === 'task' ? 'Overdue' : 'Delayed'
}
</script>

<template>
  <div class="space-y-6">
    <!-- ── Loaded ─────────────────────────────────────────────────────────
         `overview` gates this branch (not `loading`): a background refetch
         never blanks a page that already has something to show. -->
    <template v-if="overview">
      <div class="grid grid-cols-1 gap-6 lg:grid-cols-[minmax(0,1.6fr)_minmax(0,1fr)]">
        <!-- Main column: what needs the caller, then what's coming, then
             where else to go. Order is urgency-first, on purpose. The KPI
             tiles sit right under the attention band — the same signal read
             as a glance before the agenda underneath it. -->
        <div class="space-y-4">
          <MeAttentionBand :items="attention" />
          <MeOverdue :items="overdueTasks" />
          <MeDueToday :items="dueToday" />
          <MeKpiTiles :overview="overview" />
          <MeDueSoonList :items="agenda" />

          <AppCard v-if="exploreTiles.length" label="Explore" icon="i-lucide-compass">
            <div class="grid grid-cols-1 gap-2 sm:grid-cols-2">
              <NuxtLink
                v-for="tile in exploreTiles"
                :key="tile.key"
                :to="tile.to"
                class="group flex items-center gap-3 border border-surface-200 px-3 py-2.5 text-sm text-surface-600 transition hover:border-primary-400 hover:bg-surface-50 dark:border-surface-700 dark:text-surface-300 dark:hover:bg-surface-700/50"
              >
                <UIcon :name="tile.icon" class="text-sm text-surface-400 transition group-hover:text-primary-500" />
                <span class="min-w-0 truncate font-medium">{{ tile.label }}</span>
                <UIcon name="i-lucide-arrow-right" class="ml-auto shrink-0 text-2xs text-surface-300 transition group-hover:translate-x-0.5 group-hover:text-primary-500" />
              </NuxtLink>
            </div>
          </AppCard>
        </div>

        <!-- Right rail: place it on the calendar, then two glances (counts,
             recent acts) that ask nothing of the caller. -->
        <div class="space-y-4">
          <MeCalendar
            :pin-map="pinMap"
            :month="calendar.month"
            :selected-day="selectedDay"
            :loading="calendar.loading"
            :error="calendar.error"
            @select="onSelectDay"
            @prev="changeMonth(calendar.prev)"
            @next="changeMonth(calendar.next)"
            @today="changeMonth(calendar.today)"
            @retry="calendar.reload()"
          />

          <!-- Day panel — a detail beneath the calendar, not a modal over it. -->
          <AppCard v-if="selectedDay">
            <header class="mb-3 flex items-center justify-between gap-3">
              <h3 class="flex items-center gap-2 text-2xs font-semibold uppercase tracking-widest text-surface-400">
                <UIcon name="i-lucide-calendar-plus" class="text-sm text-primary-500 dark:text-primary-400" />
                {{ formatDate(selectedDay) }}
              </h3>
              <button
                type="button"
                aria-label="Close"
                class="grid h-6 w-6 flex-none place-items-center text-surface-400 transition hover:bg-surface-100 hover:text-surface-600 dark:hover:bg-surface-700 dark:hover:text-surface-300"
                @click="selectedDay = null"
              >
                <UIcon name="i-lucide-x" class="text-xs" />
              </button>
            </header>

            <UButton
              v-if="canCreateOnSelected"
              data-test="day-create"
              icon="i-lucide-plus"
              label="New task on this day"
              color="neutral"
              variant="outline"
              size="xs"
              class="mb-3"
              @click="openCreate"
            />

            <AppEmptyState
              v-if="!selectedDayItems.length"
              compact
              icon="i-lucide-calendar"
              title="Nothing due on this day"
            />
            <ul v-else class="divide-y divide-surface-200 dark:divide-surface-800">
              <li v-for="item in selectedDayItems" :key="`${item.kind}-${item.id}`" data-test="day-row">
                <NuxtLink
                  :to="item.to"
                  class="flex items-center gap-2 py-2 text-sm text-surface-700 transition-opacity hover:opacity-80 dark:text-surface-300"
                  @click="selectedDay = null"
                >
                  <span class="size-2 shrink-0 rounded-full ledger-round" :class="entityDot[item.kind]" />
                  <span class="min-w-0 flex-1 truncate">{{ item.label }}</span>
                  <AppStatusChip v-if="item.isOverdue" tone="danger" :label="lateLabel(item)" />
                  <AppStatusChip v-if="item.isPaused" tone="warn" label="Paused" />
                  <AppStatusChip v-if="item.priority" :tone="priorityTone(item.priority)" :label="item.priority" />
                  <span class="shrink-0 text-xs whitespace-nowrap text-surface-400 capitalize">{{ item.kind }}</span>
                </NuxtLink>
              </li>
            </ul>
          </AppCard>

          <TaskCreateModal
            v-model:visible="createOpen"
            :default-due-at="createDueAt"
            :default-assignee="createAssignee"
            @created="onTaskCreated"
          />

          <MeRecentActivity />
        </div>
      </div>

      <!-- Footer — the single as-of instant for the whole page, read only
           once both columns have been scanned; see `MeOverview.generatedAt`. -->
      <p class="border-t border-surface-200 pt-4 text-xs text-surface-500 dark:border-surface-800 dark:text-surface-400">
        as of {{ asOf }}
      </p>
    </template>

    <!-- ── Error ──────────────────────────────────────────────────────────
         Only reached with no overview to fall back to — a failed refetch that
         still has yesterday's data on screen keeps showing it instead. An
         alert statement, not the empty state: "nothing came back" and "there
         is nothing" are different claims. -->
    <AppFailedState
      v-else-if="error"
      title="Your dashboard could not be loaded"
      subtitle="Nothing came back for this request. Try again, and if it keeps failing tell an administrator what you see here."
      @retry="store.fetch()"
    />

    <!-- ── Loading ────────────────────────────────────────────────────────
         Also covers the single tick before `fetch()` sets `loading` — same
         "nothing to show yet" state, same skeleton. Shaped like the loaded
         grid so nothing reflows when the figures arrive. -->
    <div v-else class="grid grid-cols-1 gap-6 lg:grid-cols-[minmax(0,1.6fr)_minmax(0,1fr)]">
      <div class="space-y-4">
        <AppCard><USkeleton class="h-10" /></AppCard>
        <AppCard><USkeleton class="h-48" /></AppCard>
        <AppCard><USkeleton class="h-24" /></AppCard>
      </div>
      <div class="space-y-4">
        <AppCard><USkeleton class="h-64" /></AppCard>
        <AppCard><USkeleton class="h-22" /></AppCard>
        <AppCard><USkeleton class="h-32" /></AppCard>
      </div>
    </div>
  </div>
</template>
