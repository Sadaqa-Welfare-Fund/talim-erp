<script setup lang="ts">
import { semantic, semanticDark, surface, surfaceDark } from '~~/layers/shared/theme/tokens'

/**
 * RatioDial — ONE ratio over a shared denominator, on an SVG arc.
 *
 * A dial is the wrong instrument for a continuous metric with an arbitrary
 * ceiling, which is why gauges have a bad name. This is the case where it holds:
 * the denominator is a real count of real records, the numerator is a subset of
 * it, and the arc is therefore a share of something that exists rather than of
 * an invented maximum.
 *
 * The CENTRE CARRIES THE COUNT, not a percentage. "1" beside a label reading
 * "of 7 approved" is a fact a reader can act on; "14%" of seven partners is a
 * number that has to be converted back before it means anything.
 *
 * Never rendered alone: three dials side by side over ONE denominator is the
 * point — the arcs compare, and the shared denominator is stated once beneath.
 */
const props = withDefaults(defineProps<{
  value: number
  total: number
  label: string
  /** Semantic intent. `good` fills toward complete; `bad` fills toward alarm. */
  intent?: 'good' | 'bad' | 'neutral'
}>(), {
  intent: 'good',
})

const mode = useColorMode()
const dark = computed(() => mode.value === 'dark')

const percent = computed(() =>
  props.total > 0 ? Math.round((props.value / props.total) * 100) : 0,
)

/** Ledger semantic colours (tokens.ts): success is the primary, bad the alert. */
const colour = computed(() => {
  if (props.intent === 'bad') return dark.value ? semanticDark.danger : semantic.danger
  if (props.intent === 'neutral') return dark.value ? surfaceDark[400] : surface[500]
  return dark.value ? semanticDark.success : semantic.success
})

/** The hairline rule the arc runs in. */
const track = computed(() => (dark.value ? surfaceDark[700] : surface[200]))

// PrimeVue Knob's shape, which this replaced: a 300° arc of radius 40 in a
// 100 box, open at the bottom, from 120° clockwise over the top to 60° (SVG
// angles, y down). The value arc is the same path, dashed to its share.
const R = 40
const polar = (deg: number) => {
  const a = (deg * Math.PI) / 180
  return `${50 + R * Math.cos(a)} ${50 + R * Math.sin(a)}`
}
const ARC = `M ${polar(120)} A ${R} ${R} 0 1 1 ${polar(60)}`
const ARC_LENGTH = (300 / 360) * 2 * Math.PI * R
</script>

<template>
  <div class="flex flex-col items-center gap-1.5">
    <div class="relative">
      <svg width="76" height="76" viewBox="0 0 100 100" aria-hidden="true">
        <path :d="ARC" fill="none" :stroke="track" stroke-width="8" />
        <path
          :d="ARC"
          fill="none"
          :stroke="colour"
          stroke-width="8"
          :stroke-dasharray="`${ARC_LENGTH} ${ARC_LENGTH}`"
          :stroke-dashoffset="ARC_LENGTH * (1 - percent / 100)"
        />
      </svg>
      <!-- The count, not the percentage: a share of seven has to be converted
           back before it means anything, and the reader came for the number. -->
      <span class="pointer-events-none absolute inset-0 grid place-items-center text-[20px] font-light tabular-nums text-surface-900 dark:text-surface-50">
        {{ value }}
      </span>
    </div>
    <p class="text-center text-2xs leading-tight text-surface-500 dark:text-surface-400">
      {{ label }}
    </p>
  </div>
</template>
