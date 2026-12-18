<script setup lang="ts">
/**
 * StatusFunnel — an axis whose members are an ORDERED LIFECYCLE.
 *
 * Due diligence, project status and campaign status are state machines: the
 * repository carries their transition tables. Drawn as a list of bars, the order
 * is thrown away and the card says "one bar is long". Drawn as a progression it
 * says what a reader actually needs — where records pile up, and whether
 * anything has moved past the first stage.
 *
 *     NotStarted → InProgress → Approved → Rejected
 *         7            0           0          0
 *
 * As four bars that is a long bar. As a funnel it is "nothing has moved".
 *
 * Stage width is scaled against the LARGEST stage rather than the total, so a
 * lifecycle with one dominant stage still shows the small ones as visible marks
 * instead of slivers. Every stage prints its count, so no magnitude is left to
 * be estimated from a width.
 *
 * TERMINAL stages — the ones a record leaves the flow through — are marked
 * rather than drawn inline, because they are not "further along", they are out.
 */
import type { StatusBucket } from '~~/layers/shared/types/statistics'

const props = withDefaults(defineProps<{
  /** In the axis's own order. Never re-sorted: the order IS the meaning. */
  stages: StatusBucket[]
  /** Ids that end the flow rather than continue it. */
  terminal?: string[]
}>(), {
  terminal: () => [],
})

const peak = computed(() => Math.max(1, ...props.stages.map((s) => s.count)))

const flow = computed(() => props.stages.filter((s) => !props.terminal.includes(s.id)))
const exits = computed(() => props.stages.filter((s) => props.terminal.includes(s.id)))

const grown = ref(false)
const reduced = ref(false)
onMounted(() => {
  reduced.value = window.matchMedia?.('(prefers-reduced-motion: reduce)').matches ?? false
  requestAnimationFrame(() => { grown.value = true })
})

function barStyle(count: number, index: number) {
  return {
    width: grown.value || reduced.value ? `${Math.max((count / peak.value) * 100, count > 0 ? 6 : 2)}%` : '0%',
    transitionDelay: reduced.value ? '0ms' : `${index * 60}ms`,
  }
}
</script>

<template>
  <div>
    <ol class="space-y-1.5">
      <li v-for="(stage, i) in flow" :key="stage.id" class="flex items-center gap-2.5">
        <!-- The connector is what makes this a progression rather than a list:
             a reader follows it down and sees where the flow stops. -->
        <span class="flex w-3 shrink-0 flex-col items-center">
          <span
            class="h-2 w-2 rounded-full ledger-round"
            :class="stage.count > 0
              ? 'bg-primary-500'
              : 'border border-surface-300 bg-transparent dark:border-surface-600'"
          />
        </span>

        <span class="w-24 shrink-0 truncate text-xs text-surface-600 dark:text-surface-400">
          {{ stage.name }}
        </span>

        <div class="min-w-0 flex-1">
          <div
            class="h-5 bg-primary-500/85 transition-[width] duration-300 ease-out motion-reduce:transition-none dark:bg-primary-500/70"
            :class="stage.count === 0 ? 'bg-surface-200 dark:bg-surface-700' : ''"
            :style="barStyle(stage.count, i)"
          />
        </div>

        <span class="w-7 shrink-0 text-right text-[13px] font-semibold tabular-nums text-surface-900 dark:text-surface-100">
          {{ stage.count }}
        </span>
      </li>
    </ol>

    <!-- Exits are not "further along the flow" — they are out of it. -->
    <div v-if="exits.length" class="mt-3 flex flex-wrap items-center gap-x-4 gap-y-1 border-t border-surface-200 pt-2.5 dark:border-surface-700">
      <span
        v-for="exit in exits"
        :key="exit.id"
        class="flex items-center gap-1.5 text-2xs text-surface-400"
      >
        <UIcon name="i-lucide-log-out" class="text-[9px]" />
        {{ exit.name }}
        <span class="font-semibold tabular-nums text-surface-600 dark:text-surface-300">{{ exit.count }}</span>
      </span>
    </div>
  </div>
</template>
