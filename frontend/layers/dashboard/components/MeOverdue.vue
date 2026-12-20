<script setup lang="ts">
/**
 * MeOverdue — the signed-in caller's overdue TASKS, by name, always visible.
 *
 * WHY A SEPARATE CARD, not just the `MeAttentionBand` chip. The attention band
 * answers "is there a problem" with a count; this answers "which ones, and
 * since when" — the list a caller works through until it's the empty state
 * below. It sits directly under the attention band and above `MeDueToday`, so
 * the left column reads worst-first: overdue, then today, then the wider
 * agenda.
 *
 * ALWAYS-VISIBLE, unlike `MeAttentionBand`/`MeDueToday`'s old contract — the
 * card renders even with zero rows, showing "No overdue tasks" via
 * `AppEmptyState` in place of the list. An all-clear here is worth stating,
 * not omitting: overdue is the one signal a caller should be able to confirm
 * is empty, not just infer from absence.
 *
 * ROSE tint, same fill `MeAttentionBand` uses (`bg-rose-50` /
 * `dark:bg-rose-500/12`) — this list IS the rose count from the attention
 * band's "N tasks overdue" chip, broken out by name. The `!` overrides on
 * `AppCard`'s own `border`/`bg` utility classes are needed for the same
 * reason `MeAttentionBand`/`MeDueToday` need them: both classes land in the
 * same Tailwind layer as AppCard's base ones, so an unmarked override loses
 * the cascade.
 *
 * PRIORITY TONE comes from `useMeDashboard`'s `priorityTone`, shared by
 * every dashboard row — see `MeDueToday.vue` on why it is not the tasks
 * layer's own.
 */
import { priorityTone } from '~~/layers/dashboard/composables/useMeDashboard'
import type { DueTodayTask } from '~~/layers/dashboard/composables/useMeDashboard'

const props = defineProps<{ items: DueTodayTask[] }>()
const { formatDate } = useAppFormatters()

</script>

<template>
  <AppCard class="!border-rose-200 !bg-rose-50/60 dark:!border-rose-500/30 dark:!bg-rose-500/10">
    <header class="mb-3 flex items-center gap-2">
      <UIcon name="i-lucide-triangle-alert" class="text-sm text-rose-600 dark:text-rose-300" />
      <h3 class="text-sm font-semibold text-rose-900 dark:text-rose-100">
        Overdue <span class="font-medium text-rose-600 dark:text-rose-300">· {{ props.items.length }}</span>
      </h3>
    </header>

    <AppEmptyState v-if="!props.items.length" compact icon="i-lucide-circle-check" title="No overdue tasks" />
    <ul v-else class="divide-y divide-rose-200/70 dark:divide-rose-500/20">
      <li v-for="item in props.items" :key="item.id">
        <NuxtLink
          :to="item.to"
          class="flex items-center gap-3 py-2 text-sm text-rose-950 transition-opacity hover:opacity-80 dark:text-rose-50"
        >
          <span class="min-w-0 flex-1 truncate font-medium">{{ item.title }}</span>
          <AppStatusChip :tone="priorityTone(item.priority)" :label="item.priority" />
          <span class="shrink-0 text-xs whitespace-nowrap text-rose-700/80 dark:text-rose-300/80">
            {{ formatDate(item.dueAt) }}
          </span>
        </NuxtLink>
      </li>
    </ul>
  </AppCard>
</template>
