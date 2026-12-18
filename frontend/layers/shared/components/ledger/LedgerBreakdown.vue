<!-- Copied from sadaqa_erp/frontends/erp-web/layers/shared/components/ledger/LedgerBreakdown.vue @ be50a83a (2026-09-29); sadaqa evolves it independently. -->
<script setup lang="ts">
import type { PlainBreakdownSegment } from '../../types'

/**
 * LedgerBreakdown — a proportional breakdown, as one cell of a band.
 *
 * Same reading as AppBreakdownCard: bar length is relative to the LARGEST
 * segment ("how do these compare"), the percentage is relative to the total
 * ("how much of the whole"). Two differences, both deliberate:
 *
 *  - NO PER-SEGMENT COLOUR. AppBreakdownCard rotates a six-hue nominal
 *    palette so adjacent rows stay apart. On this surface the label already
 *    separates the rows, and six saturated hues on warm paper is the exact
 *    "admin template" tell the surface exists to remove. Ranking is carried by
 *    bar length and sort order, which is what the reader was using anyway.
 *    `segment.bgClass` is therefore accepted and ignored.
 *  - NO CARD. It renders as a band cell, so three breakdowns side by side are
 *    one ruled table rather than three floating boxes.
 */
interface Props {
  title: string
  segments: PlainBreakdownSegment[]
  viewAllTo?: string
  emptyLabel?: string
  limit?: number
  loading?: boolean
  sort?: boolean
  /**
   * Denominator for the percentage. Pass explicitly when segments don't
   * partition the whole — someone with no department is absent from the rows
   * but still counts as active.
   */
  total?: number
  showPercent?: boolean
}

const props = withDefaults(defineProps<Props>(), {
  // Explicit undefined defaults satisfy sadaqa's vue/require-default-prop lint.
  viewAllTo: undefined,
  total: undefined,
  limit: 5,
  emptyLabel: 'No data yet',
  loading: false,
  sort: true,
})

const expanded = ref(false)
const NuxtLinkComponent = resolveComponent('NuxtLink')

const ordered = computed(() =>
  props.sort ? [...props.segments].sort((a, b) => b.count - a.count) : props.segments,
)

/** Bar scale. Floor of 1 so an all-zero breakdown renders flat, not NaN. */
const max = computed(() => Math.max(...ordered.value.map(s => s.count), 1))

const denominator = computed(() =>
  props.total ?? ordered.value.reduce((sum, s) => sum + s.count, 0),
)

const visible = computed(() =>
  expanded.value ? ordered.value : ordered.value.slice(0, props.limit),
)

const hasOverflow = computed(() => ordered.value.length > props.limit)

function percentOf(count: number): string {
  if (denominator.value <= 0) return '0%'
  return `${Math.round((count / denominator.value) * 100)}%`
}
</script>

<template>
  <div class="ledger-cell px-4 py-4 sm:px-5 sm:py-5 flex flex-col">
    <div class="flex items-baseline justify-between gap-3 rule-hair border-b pb-2 mb-3.5">
      <h3 class="ledger-label text-surface-900 dark:text-surface-100">
        {{ title }}
      </h3>
      <NuxtLink
        v-if="viewAllTo"
        :to="viewAllTo"
        class="quiet-action -mr-2 ledger-label text-primary-700 dark:text-primary-400 no-underline shrink-0 hover:bg-primary-50 dark:hover:bg-primary-950/30"
      >
        View all
      </NuxtLink>
    </div>

    <!-- Rows matching the real layout so nothing shifts when data lands. -->
    <ul v-if="loading" class="space-y-3.5">
      <li v-for="i in 4" :key="i">
        <div class="flex items-baseline justify-between gap-2 mb-1.5">
          <USkeleton class="flex-1 max-w-[60%]" style="height:0.8125rem" />
          <USkeleton class="shrink-0" style="width:1.5rem;height:0.8125rem" />
        </div>
        <USkeleton class="" style="height:0.1875rem" />
      </li>
    </ul>

    <p
      v-else-if="ordered.length === 0"
      class="text-body leading-relaxed text-surface-500 dark:text-surface-400 py-1"
    >
      {{ emptyLabel }}
    </p>

    <ul v-else class="space-y-3.5">
      <li v-for="seg in visible" :key="seg.key">
        <component
          :is="seg.to ? NuxtLinkComponent : 'div'"
          :to="seg.to"
          class="block group no-underline focus:outline-none focus-visible:outline-2 focus-visible:outline-primary-600 focus-visible:outline-offset-2"
        >
          <div class="flex items-baseline justify-between gap-3 mb-1.5">
            <span
              class="text-body text-surface-700 dark:text-surface-200 truncate transition-colors"
              :class="seg.to ? 'group-hover:text-primary-700 dark:group-hover:text-primary-400' : ''"
            >{{ seg.label }}</span>
            <span class="flex items-baseline gap-2 shrink-0">
              <span
                v-if="showPercent"
                class="ledger-label text-surface-400 dark:text-surface-500"
              >{{ percentOf(seg.count) }}</span>
              <span
                class="ledger-figure text-base text-surface-900 dark:text-surface-100"
              >{{ seg.count }}</span>
            </span>
          </div>
          <!--
            Decorative: the count and percentage directly above say the same
            thing in text, so announcing the bar would only be noise.
          -->
          <div class="h-[3px] bg-surface-200 dark:bg-surface-700" aria-hidden="true">
            <div
              class="h-full bg-primary-700 dark:bg-primary-400 transition-[width] duration-300 ease-out motion-reduce:transition-none"
              :style="{ width: `${(seg.count / max) * 100}%` }"
            />
          </div>
        </component>
      </li>
    </ul>

    <button
      v-if="hasOverflow && !loading"
      type="button"
      class="quiet-action -ml-2 mt-3 ledger-label text-primary-700 dark:text-primary-400 hover:bg-primary-50 dark:hover:bg-primary-950/30 self-start"
      :aria-expanded="expanded"
      @click="expanded = !expanded"
    >
      <template v-if="expanded">Show fewer</template>
      <template v-else>Show all {{ ordered.length }}</template>
    </button>
  </div>
</template>
