<script setup lang="ts">
/**
 * CampaignRun — the run line: the date window, a thin bar marking where today
 * sits inside it, and what that means ("89 days left", "Starts in 45 days").
 * Amber is the act-on-me state (`overdue`). Derived from the row alone; see
 * `campaignRun`.
 *
 * `inline` lays the label beside the window on one line (the phone row);
 * by default they stack over the bar (the desktop Run column).
 */
import type { CampaignListItem } from '~~/layers/campaigns/types/campaign'
import { campaignRun, type CampaignRunTone } from '~~/layers/campaigns/utils/campaign-run'

const props = defineProps<{
  campaign: Pick<CampaignListItem, 'startDate' | 'endDate' | 'status'>
  inline?: boolean
}>()

const { formatDateRange } = useAppFormatters()

const run = computed(() => campaignRun(props.campaign))
const range = computed(() => formatDateRange(props.campaign.startDate, props.campaign.endDate))

const TONE: Record<CampaignRunTone, { track: string, fill: string, ink: string }> = {
  running: {
    track: 'bg-surface-200 dark:bg-surface-700',
    fill: 'bg-primary-600 dark:bg-primary-400',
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
  ended: {
    track: 'bg-surface-200 dark:bg-surface-700',
    fill: 'bg-surface-400 dark:bg-surface-500',
    ink: 'text-surface-500 dark:text-surface-400',
  },
}
const tone = computed(() => TONE[run.value.tone])
</script>

<template>
  <div
    data-test="campaign-run"
    :data-tone="run.tone"
    :aria-label="`${range}, ${run.label}`"
    class="flex min-w-0 flex-col gap-1"
  >
    <div class="flex min-w-0 gap-2" :class="inline ? 'items-baseline justify-between' : 'flex-col items-start gap-0.5'">
      <span class="truncate text-[13px] tabular-nums text-surface-600 dark:text-surface-400">{{ range }}</span>
      <span
        class="shrink-0 font-display text-xs font-semibold uppercase tracking-wide tabular-nums"
        :class="tone.ink"
      >{{ run.label }}</span>
    </div>
    <div aria-hidden="true" class="h-1 w-full overflow-hidden" :class="tone.track">
      <div data-test="campaign-run-fill" class="h-full" :class="tone.fill" :style="{ width: `${run.fill}%` }" />
    </div>
  </div>
</template>
