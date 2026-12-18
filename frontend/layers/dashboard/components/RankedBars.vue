<script setup lang="ts">
/**
 * RankedBars — an OPEN axis, in the order the server ranked it.
 *
 * Open axes come from catalogues: only values in use, ordered by count
 * descending, ids that are per-environment GUIDs or raw strings. So there is no
 * presentation registry to key on, no zero to seed, and no ceiling on length —
 * which is why this caps what it draws and discloses the remainder rather than
 * dropping it silently.
 *
 * Bars are scaled against the LARGEST BUCKET, not against the module total. An
 * open axis is often a long tail of ones and twos; scaled against a total they
 * would all render as slivers and compare nothing. The counts are printed, so no
 * magnitude is lost by scaling to the head.
 *
 * An empty axis renders its empty state, never a zero row: zero is a
 * measurement, an absent axis is the absence of one, and in a fresh environment
 * every open axis is empty.
 */
import type { StatusBucket } from '~~/layers/shared/types/statistics'

const props = withDefaults(defineProps<{
  buckets: StatusBucket[]
  /** How many rows to draw before disclosing the remainder. */
  cap?: number
  emptyText?: string
}>(), {
  cap: 5,
  emptyText: 'Nothing recorded yet',
})

const shown = computed(() => props.buckets.slice(0, props.cap))
const hidden = computed(() => Math.max(0, props.buckets.length - props.cap))
const peak = computed(() => Math.max(1, ...props.buckets.map((b) => b.count)))

const grown = ref(false)
const reduced = ref(false)
onMounted(() => {
  reduced.value = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false
  requestAnimationFrame(() => { grown.value = true })
})

function barStyle(value: number, index: number) {
  return {
    width: grown.value || reduced.value ? `${(value / peak.value) * 100}%` : '0%',
    transitionDelay: reduced.value ? '0ms' : `${index * 40}ms`,
  }
}
</script>

<template>
  <p v-if="!buckets.length" class="text-[13px] text-surface-400">{{ emptyText }}</p>

  <template v-else>
    <ul class="space-y-2">
      <li v-for="(bucket, i) in shown" :key="bucket.id" class="flex items-center gap-3">
        <span class="w-28 shrink-0 truncate text-[13px] text-surface-600 dark:text-surface-400">
          {{ bucket.name }}
        </span>
        <div class="h-1.5 min-w-0 flex-1 overflow-hidden bg-surface-100 dark:bg-surface-700">
          <div
            class="h-full bg-primary-400 transition-[width] duration-300 ease-out motion-reduce:transition-none dark:bg-primary-500"
            :style="barStyle(bucket.count, i)"
          />
        </div>
        <span class="w-7 shrink-0 text-right text-[13px] font-semibold tabular-nums text-surface-900 dark:text-surface-100">
          {{ bucket.count }}
        </span>
      </li>
    </ul>

    <p v-if="hidden" class="mt-2 text-2xs text-surface-400">+{{ hidden }} more</p>
  </template>
</template>
