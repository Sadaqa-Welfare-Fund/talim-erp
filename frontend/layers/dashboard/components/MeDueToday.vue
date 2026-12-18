<script setup lang="ts">
/**
 * MeDueToday — the signed-in caller's TASKS due before today ends, pulled
 * out of the wider 7-day agenda and given weight of its own.
 *
 * WHY A SEPARATE CARD, not just a filter on `MeDueSoonList`. `MeAttentionBand`
 * answers "what's already wrong" (overdue, blocked); this answers "what does
 * TODAY ask of me" — the one list a caller should be able to clear before
 * logging off. It sits directly under the attention band so the two together
 * read as the whole of what needs the caller right now. `MeDueSoonList`
 * further down still lists today's tasks again inside the full 7-day view —
 * that repeat is intended, not a bug: this card exists to highlight, not to
 * replace, the fuller list.
 *
 * ALWAYS-VISIBLE, unlike `MeAttentionBand`'s hide-when-empty contract — the
 * card renders even with zero rows, showing "Nothing due today" via
 * `AppEmptyState` in place of the list. Paired with the always-visible
 * `MeOverdue` above it, the two together give the caller a fixed, dependable
 * spot to confirm both "what's late" and "what's due today" are clear, rather
 * than inferring an all-clear from a card's absence.
 *
 * PRIMARY tint, not `MeAttentionBand`'s rose. A task due today is the day's
 * work, not a problem to flag — rose is reserved for things already wrong.
 * The `!` overrides on `AppCard`'s own `border`/`bg` utility classes are
 * needed for the same reason `MeAttentionBand` needs them: both classes land
 * in the same Tailwind layer as AppCard's base ones, so an unmarked override
 * loses the cascade.
 *
 * PRIORITY TONE is a small local map, not an import of
 * `layers/tasks/constants/task-status.ts`'s `priorityTone` — dashboard
 * components do not reach into peer domain layers (each imports itself plus
 * `shared`), so the dashboard keeps its own four-value map (`priorityTone` in
 * `useMeDashboard`) rather than crossing that boundary for one function. The one exception is `useMeDashboard`,
 * which imports `TASK_PAGES` so a row links to its task, not the list.
 */
import { priorityTone } from '~~/layers/dashboard/composables/useMeDashboard'
import type { DueTodayTask } from '~~/layers/dashboard/composables/useMeDashboard'

const props = defineProps<{ items: DueTodayTask[] }>()
const { formatDateTime } = useAppFormatters()


/**
 * `formatDateTime` returns "DD/MM/YYYY HH:mm" (date and time separated by a
 * single space — see `useAppFormatters`). The date half is redundant here
 * (the card title already says "today"), so this takes only the trailing
 * time segment rather than introducing a new time-only formatter.
 */
function dueTime(iso: string): string {
  return formatDateTime(iso).split(' ').pop() ?? ''
}
</script>

<template>
  <AppCard class="!border-primary-200 !bg-primary-50 dark:!border-primary-900/50 dark:!bg-primary-950/30">
    <header class="mb-3 flex items-center gap-2">
      <UIcon name="i-lucide-clock" class="text-sm text-primary-600 dark:text-primary-400" />
      <h3 class="text-sm font-semibold text-primary-950 dark:text-primary-50">
        Due today <span class="font-medium text-primary-700 dark:text-primary-400">· {{ props.items.length }}</span>
      </h3>
    </header>

    <AppEmptyState v-if="!props.items.length" compact icon="i-lucide-circle-check" title="Nothing due today" />
    <ul v-else class="divide-y divide-primary-200/70 dark:divide-primary-900/40">
      <li v-for="item in props.items" :key="item.id">
        <NuxtLink
          :to="item.to"
          class="flex items-center gap-3 py-2 text-sm text-primary-950 transition-opacity hover:opacity-80 dark:text-primary-50"
        >
          <span class="min-w-0 flex-1 truncate font-medium">{{ item.title }}</span>
          <AppStatusChip :tone="priorityTone(item.priority)" :label="item.priority" />
          <span class="shrink-0 text-xs whitespace-nowrap text-primary-700/80 dark:text-primary-300/80">
            {{ dueTime(item.dueAt) }}
          </span>
        </NuxtLink>
      </li>
    </ul>
  </AppCard>
</template>
