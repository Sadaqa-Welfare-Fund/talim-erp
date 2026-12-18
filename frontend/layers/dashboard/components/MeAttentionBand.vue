<script setup lang="ts">
/**
 * MeAttentionBand — the things that need the signed-in user to act, as a
 * single scannable strip.
 *
 * Renders nothing (not even an empty AppCard) when there is nothing to flag —
 * the parent dashboard decides where a gap goes, this component never reserves
 * space for an all-clear state.
 *
 * Tinted rose, not just outlined — this is the one card on the dashboard that
 * asks for action, so it carries the alert fill `TaskDetailHeader` uses for
 * an overdue banner (`bg-rose-50` / `dark:bg-rose-500/12`), not just the
 * border. `!` is needed on both: `AppCard`'s own `bg-surface-0` / `border`
 * classes render in the same utility layer, so an unmarked override loses the
 * cascade. Builds its own header rather than `AppCard`'s `label` prop — that
 * prop is fixed at an 11px all-caps eyebrow, tuned for a quiet neutral card;
 * on a tinted alert card the title needs to read as the CONTENT, not a label
 * above it, so it takes AppCard's sentence-case string at a size and weight
 * that hold up against the fill.
 */
import type { AttentionItem } from '~~/layers/dashboard/composables/useMeDashboard'

const props = defineProps<{ items: AttentionItem[] }>()
</script>

<template>
  <AppCard
    v-if="props.items.length"
    class="!border-rose-200 !bg-rose-50/60 dark:!border-rose-500/30 dark:!bg-rose-500/10"
  >
    <header class="mb-3 flex items-center gap-2">
      <UIcon name="i-lucide-triangle-alert" class="text-sm text-rose-600 dark:text-rose-300" />
      <h3 class="text-sm font-semibold text-rose-900 dark:text-rose-100">
        Needs attention <span class="font-medium text-rose-600 dark:text-rose-300">· {{ props.items.length }}</span>
      </h3>
    </header>
    <div class="flex flex-wrap gap-2">
      <NuxtLink
        v-for="item in props.items"
        :key="`${item.kind}-${item.label}`"
        :to="item.to"
        class="transition-opacity hover:opacity-80"
      >
        <AppStatusChip :label="item.label" :tone="item.tone" />
      </NuxtLink>
    </div>
  </AppCard>
</template>
