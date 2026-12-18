<script setup lang="ts">
import type { PartnerDetail } from '~~/layers/partners/types/partner'

const props = defineProps<{ partner: PartnerDetail }>()

// The detail returns a flat `programAreaJudgements` list; split by role for display.
const byRole = (role: string) =>
  props.partner.programAreaJudgements.filter((j) => j.role === role)

const groups = computed(() => [
  { key: 'rec', title: '✓ Recommended For', items: byRole('RecommendedFor'), chip: 'bg-green-100 text-green-800 dark:bg-green-950/40 dark:text-green-300' },
  { key: 'cau', title: '⚠ Use Caution For', items: byRole('CautionFor'), chip: 'bg-amber-100 text-amber-800 dark:bg-amber-950/40 dark:text-amber-300' },
  { key: 'avo', title: '✗ Avoid For', items: byRole('AvoidFor'), chip: 'bg-rose-100 text-rose-800 dark:bg-rose-950/40 dark:text-rose-300' },
])
</script>

<template>
  <!-- `surface-800` in dark, matching `AppCard` and the header above it: the
       theme names surface-800 as the card layer (`tokens.ts` → `card.dark`).
       Light mode is unchanged — it was already `surface-0`. -->
  <div class="border border-surface-200 bg-surface-0 p-5 dark:border-surface-700 dark:bg-surface-800">
    <div class="mb-4 flex items-center gap-2">
      <UIcon name="i-lucide-lightbulb" class="text-sm text-surface-500 dark:text-surface-400" />
      <h3 class="text-sm font-semibold text-surface-900 dark:text-surface-100">Quick Decision Summary</h3>
    </div>

    <div class="grid grid-cols-1 gap-4 md:grid-cols-3">
      <div v-for="g in groups" :key="g.key">
        <p class="mb-1.5 text-2xs font-semibold uppercase tracking-wide text-surface-500 dark:text-surface-400">
          {{ g.title }}
        </p>
        <div class="flex flex-wrap gap-1.5">
          <span
            v-for="item in g.items"
            :key="item.id"
            class="px-2 py-0.5 text-xs font-medium"
            :class="g.chip"
          >
            {{ item.name }}
          </span>
          <span v-if="!g.items.length" class="text-xs text-surface-400">None</span>
        </div>
      </div>
    </div>

    <div v-if="partner.recommendationSummary" class="mt-3 border-t border-surface-200/60 pt-3 dark:border-surface-700/60">
      <p class="mb-1.5 text-2xs font-semibold uppercase tracking-wide text-surface-500 dark:text-surface-400">
        Recommendation Summary
      </p>
      <p class="text-xs italic text-surface-500 dark:text-surface-400">{{ partner.recommendationSummary }}</p>
    </div>
  </div>
</template>
