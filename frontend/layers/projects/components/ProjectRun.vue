<script setup lang="ts">
/**
 * ProjectRun — the run line on a project row: the date window, a thin bar
 * marking where today sits inside it, and what that means ("89 days left",
 * "Delayed · 11 days", "Ongoing"). `CampaignRun`'s sibling; derived from the
 * row alone, the Delayed and Paused flags included (see `projectRun`).
 *
 * The window says "From 1 Nov 2026" when there is no end (ongoing), and "No
 * dates yet" when there is no start.
 *
 * `inline` lays the label beside the window on one line (the phone row) —
 * the desktop column does the same, as the design does: the bar below both.
 */
import { projectRun, type ProjectRunInput, type ProjectRunTone } from '~~/layers/projects/utils/project-run'

const props = defineProps<{ project: ProjectRunInput }>()

const { formatDate, formatDateRange } = useAppFormatters()

const run = computed(() => projectRun(props.project))
const range = computed(() => {
  const { startDate, endDate } = props.project
  if (!startDate) return 'No dates yet'
  if (!endDate) return `From ${formatDate(startDate)}`
  return formatDateRange(startDate, endDate)
})
const ariaLabel = computed(() => (run.value.label ? `${range.value}, ${run.value.label}` : range.value))

const TONE: Record<ProjectRunTone, { track: string, fill: string, ink: string }> = {
  running: {
    track: 'bg-surface-200 dark:bg-surface-700',
    fill: 'bg-primary-600 dark:bg-primary-400',
    ink: 'text-primary-700 dark:text-primary-300',
  },
  ongoing: {
    track: 'bg-surface-200 dark:bg-surface-700',
    fill: 'bg-primary-200 dark:bg-primary-800',
    ink: 'text-primary-700 dark:text-primary-300',
  },
  upcoming: {
    track: 'bg-blue-50 dark:bg-blue-950',
    fill: 'bg-blue-600',
    ink: 'text-blue-700 dark:text-blue-300',
  },
  overdue: {
    track: 'bg-amber-50 dark:bg-amber-950',
    fill: 'bg-amber-600 dark:bg-amber-500',
    ink: 'text-amber-700 dark:text-amber-400',
  },
  paused: {
    track: 'bg-surface-200 dark:bg-surface-700',
    fill: 'bg-surface-500 dark:bg-surface-400',
    ink: 'text-surface-600 dark:text-surface-300',
  },
  ended: {
    track: 'bg-surface-200 dark:bg-surface-700',
    fill: 'bg-surface-400 dark:bg-surface-500',
    ink: 'text-surface-500 dark:text-surface-400',
  },
  closed: {
    track: 'bg-surface-200 dark:bg-surface-700',
    fill: 'bg-surface-400 dark:bg-surface-500',
    ink: 'text-surface-500 dark:text-surface-400',
  },
  undated: {
    track: 'bg-surface-200 dark:bg-surface-700',
    fill: 'bg-surface-400 dark:bg-surface-500',
    ink: 'text-surface-500 dark:text-surface-400',
  },
}
const tone = computed(() => TONE[run.value.tone])
</script>

<template>
  <div
    data-test="project-run"
    :data-tone="run.tone"
    :aria-label="ariaLabel"
    class="flex min-w-0 flex-col gap-1"
  >
    <div class="flex min-w-0 items-baseline justify-between gap-2">
      <span
        class="truncate text-[13px] tabular-nums"
        :class="project.startDate ? 'text-surface-600 dark:text-surface-400' : 'italic text-surface-400 dark:text-surface-500'"
      >{{ range }}</span>
      <span
        v-if="run.label"
        class="shrink-0 font-display text-xs font-semibold uppercase tracking-wide tabular-nums"
        :class="tone.ink"
      >{{ run.label }}</span>
    </div>
    <div aria-hidden="true" class="h-1 w-full overflow-hidden" :class="tone.track">
      <div data-test="project-run-fill" class="h-full" :class="tone.fill" :style="{ width: `${run.fill}%` }" />
    </div>
  </div>
</template>
