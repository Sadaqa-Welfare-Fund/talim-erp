<script setup lang="ts">
/**
 * MeDueSoonList — the signed-in user's next 7 days, merged across tasks,
 * projects and campaigns into one soonest-first list.
 *
 * The entity dot is the only colour signal (no chip, no border) — the row is
 * scanned by date, not by module, so the dot stays quiet and the label reads
 * as plain text.
 */
import type { AgendaItem } from '~~/layers/dashboard/composables/useMeDashboard'
import { entityDot } from '~~/layers/shared/theme/tokens'

const props = defineProps<{ items: AgendaItem[] }>()
const { formatDate } = useAppFormatters()
</script>

<template>
  <AppCard :label="`Due next 7 days · ${props.items.length}`" icon="i-lucide-calendar">
    <AppEmptyState
      v-if="!props.items.length"
      compact
      icon="i-lucide-circle-check"
      title="Nothing due in the next 7 days"
    />
    <ul v-else class="divide-y divide-surface-200 dark:divide-surface-800">
      <li v-for="item in props.items" :key="item.id">
        <NuxtLink
          :to="item.to"
          class="flex items-center gap-2 py-2 text-sm text-surface-700 transition-opacity hover:opacity-80 dark:text-surface-300"
        >
          <span class="size-2 shrink-0 rounded-full ledger-round" :class="entityDot[item.kind]" />
          <span class="truncate">{{ item.label }}</span>
          <span class="ml-auto shrink-0 text-xs whitespace-nowrap text-surface-400 capitalize">
            {{ item.kind }} · {{ formatDate(item.date) }}
          </span>
        </NuxtLink>
      </li>
    </ul>
  </AppCard>
</template>
