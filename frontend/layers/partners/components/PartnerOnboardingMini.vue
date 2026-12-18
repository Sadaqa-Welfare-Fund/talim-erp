<script setup lang="ts">
/**
 * PartnerOnboardingMini — the onboarding journey at list-row size: five
 * squares joined by a line, a caption and a count.
 *
 * A square is a step; the line into a square fills once that step is done.
 * The caption names the step the partner waits on, or the status once the
 * partner has left the journey. Everything comes from `deriveJourney`, the
 * same predicates the detail page's timeline uses.
 *
 * ONE IMAGE TO A SCREEN READER (`role="img"` + label): five unlabelled squares
 * read out one by one would be noise in every row of the table.
 */
import type { JourneyNode, JourneyState } from '~~/layers/partners/constants/partner-onboarding'
import { deriveJourney } from '~~/layers/partners/constants/partner-onboarding'
import type { PartnerListItem } from '~~/layers/partners/types/partner'

const props = defineProps<{
  partner: Pick<PartnerListItem, 'status' | 'dueDiligenceStatus' | 'mouSigned' | 'approvedForNewProjects'>
}>()

const journey = computed(() => deriveJourney(props.partner))
const count = computed(() => `${journey.value.doneCount}/${journey.value.total}`)
const dormant = computed(() => journey.value.state === 'suspended' || journey.value.state === 'archived')

const CAPTION_CLASS: Record<JourneyState, string> = {
  progress: 'text-surface-900 dark:text-surface-50',
  complete: 'text-primary-700 dark:text-primary-400',
  blocked: 'text-red-600 dark:text-red-400',
  suspended: 'text-amber-700 dark:text-amber-400',
  archived: 'text-surface-500 dark:text-surface-400',
}

function nodeClass(node: JourneyNode): string {
  if (node.state === 'done') return dormant.value ? 'bg-surface-400' : 'bg-primary-600'
  if (node.state === 'current' && !dormant.value) {
    return journey.value.state === 'blocked'
      ? 'border-2 border-red-600 bg-red-600'
      : 'border-2 border-amber-500 bg-amber-50 dark:bg-amber-950'
  }
  return 'border-[1.5px] border-surface-300 bg-white dark:border-surface-600 dark:bg-surface-900'
}

function lineClass(node: JourneyNode): string {
  if (node.state !== 'done') return 'bg-surface-200 dark:bg-surface-700'
  return dormant.value ? 'bg-surface-400' : 'bg-primary-600'
}

function nodeTitle(node: JourneyNode): string {
  if (node.state === 'done') return `${node.title} — done`
  if (node.state === 'current') return `${node.title} — current`
  return node.title
}
</script>

<template>
  <div
    role="img"
    :aria-label="`Onboarding ${count}, ${journey.caption}`"
    :data-journey="journey.state"
    class="flex w-full min-w-30 max-w-44 flex-col gap-1.5"
  >
    <div class="flex items-baseline justify-between gap-2 leading-none">
      <span class="truncate text-[13px] font-semibold" :class="CAPTION_CLASS[journey.state]">
        {{ journey.caption }}
      </span>
      <span class="text-xs tabular-nums text-surface-500 dark:text-surface-400">{{ count }}</span>
    </div>
    <div class="flex items-center" aria-hidden="true">
      <template v-for="(node, i) in journey.nodes" :key="node.key">
        <span v-if="i > 0" class="h-0.5 flex-1" :class="lineClass(node)" />
        <span
          :data-node="node.state"
          :title="nodeTitle(node)"
          class="box-border size-2.5 shrink-0"
          :class="nodeClass(node)"
        />
      </template>
    </div>
  </div>
</template>
