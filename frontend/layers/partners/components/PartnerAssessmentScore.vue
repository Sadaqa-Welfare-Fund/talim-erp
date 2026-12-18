<script setup lang="ts">
/**
 * PartnerAssessmentScore — the partner's assessment figure, typeset rather than
 * tiled. Ported from PartnerDetailHeader.
 *
 * It arrives without its rating count, so the readout supplies the one piece of
 * context it holds: THE CEILING (`RATING_MAX`, the constant that bounds the
 * rating form) — 3.83 means nothing until you know the scale ends at 5. Toned
 * by `scoreTone`, on the numerals only; no meter and no stars (stars are the
 * rating action's vocabulary). A null score is "No ratings yet" — never 0.00,
 * which is outside the band, and never an em dash, which reads as a recorded blank.
 */
import { SCORE_TEXT, scoreTone } from '~~/layers/partners/constants/partner-status'
import { RATING_MAX } from '~~/layers/partners/types/partner-assessment'

const props = defineProps<{ score: number | null }>()

// One string: the figure and its ceiling are one statement.
const label = computed(() =>
  props.score == null
    ? 'Assessment score: not assessed'
    : `Assessment score: ${props.score.toFixed(2)} out of ${RATING_MAX}`,
)
</script>

<template>
  <div class="text-right" :aria-label="label">
    <p class="text-2xs font-semibold uppercase tracking-wide text-surface-400">Assessment</p>
    <p v-if="score != null" class="mt-0.5 flex items-baseline justify-end gap-1">
      <span class="text-2xl font-bold leading-none tabular-nums" :class="SCORE_TEXT[scoreTone(score)]">
        {{ score.toFixed(2) }}
      </span>
      <span class="text-sm font-medium text-surface-400">/ {{ RATING_MAX }}</span>
    </p>
    <p v-else class="mt-0.5 text-[13px] font-medium text-surface-400">No ratings yet</p>
  </div>
</template>
