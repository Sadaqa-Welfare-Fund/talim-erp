<script setup lang="ts">
/**
 * StatRail — figures over a SHARED DENOMINATOR, or a closed axis.
 *
 * The denominator is declared ONCE for the group instead of repeated per row.
 * Repeating it would be decoration; stating it once is structure, and it is what
 * lets the rows be compared by eye — the ragged right edge becomes the reading.
 *
 * DOMAIN ORDER, never count order. A closed axis keeps its own sequence even
 * where that leaves a zero between two non-zero members: re-sorting a fixed enum
 * by count means a reader cannot find a member where they last saw it, which is
 * the entire value of a fixed order. Ranking belongs to `RankedBars`, which is
 * for open axes.
 *
 * Bars grow from zero on mount, staggered. Not decoration: several rails on this
 * page are legitimately empty, and an unanimated empty bar is indistinguishable
 * from one that failed to render.
 */
type Fill = 'primary' | 'danger' | 'warn' | 'success' | 'info' | 'neutral'

export interface RailRow {
  label: string
  value: number
  /** Set only where the destination list can express this figure as a filter. */
  to?: string
}

const props = withDefaults(defineProps<{
  rows: RailRow[]
  /** The shared denominator. Bar widths are shares of it. */
  total: number
  /** Default fill for rows that do not override it. */
  fill?: Fill
  /** Index the animation stagger starts from, so stacked rails do not restart. */
  staggerFrom?: number
}>(), {
  fill: 'primary',
  staggerFrom: 0,
})

const FILLS: Record<Fill, string> = {
  primary: 'bg-primary-500',
  danger: 'bg-rose-500',
  warn: 'bg-amber-500',
  success: 'bg-green-500',
  info: 'bg-sky-500',
  neutral: 'bg-surface-400 dark:bg-surface-500',
}

function share(value: number): number {
  return props.total > 0 ? (value / props.total) * 100 : 0
}

const grown = ref(false)
const reduced = ref(false)
onMounted(() => {
  reduced.value = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false
  requestAnimationFrame(() => { grown.value = true })
})

function barStyle(value: number, index: number) {
  return {
    width: grown.value || reduced.value ? `${share(value)}%` : '0%',
    transitionDelay: reduced.value ? '0ms' : `${(props.staggerFrom + index) * 40}ms`,
  }
}
</script>

<template>
  <ul class="space-y-2">
    <li v-for="(row, i) in rows" :key="row.label" class="flex items-center gap-3">
      <component
        :is="row.to ? 'NuxtLink' : 'span'"
        :to="row.to"
        class="w-36 shrink-0 truncate text-[13px]"
        :class="row.to
          ? 'text-surface-600 hover:text-primary-600 hover:underline dark:text-surface-400 dark:hover:text-primary-400'
          : 'text-surface-600 dark:text-surface-400'"
      >
        {{ row.label }}
      </component>

      <div class="h-1.5 min-w-0 flex-1 overflow-hidden bg-surface-100 dark:bg-surface-700">
        <div
          class="h-full transition-[width] duration-300 ease-out motion-reduce:transition-none"
          :class="FILLS[fill]"
          :style="barStyle(row.value, i)"
        />
      </div>

      <span class="w-7 shrink-0 text-right text-[13px] font-semibold tabular-nums text-surface-900 dark:text-surface-100">
        {{ row.value }}
      </span>
    </li>
  </ul>
</template>
