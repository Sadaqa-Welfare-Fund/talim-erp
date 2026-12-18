<script setup lang="ts">
/**
 * AppStatCard — dashboard metric tile, printed by LedgerMetric.
 *
 * Kept as the call-site API every dashboard already uses; the tile itself is
 * Ledger's label → figure anatomy (a zero sets back to the rule colour, the
 * figure is condensed and large).
 *
 * `icon` prints small before the label, with no tile (the coloured icon bubble
 * was the decoration Ledger's metric removed); `accent` — a class string from
 * the theme's `entity` palette — colours that icon with the entity's INK only
 * (its tint is dropped), so a list page's total names its module in the hue the
 * sidebar, chips and detail header use. With no accent the icon takes the
 * label's muted ink. `variant` is still accepted so no caller breaks, but
 * Ledger's metric has one figure size. `tone` is the figure's ink, and only
 * for act-on-me counts: `danger` prints in the alert ink, `warn` in the flash
 * ink, everything else in plain ink.
 *
 * The hairline frame is added here because talim lays these tiles out in
 * gapped grids, not in a ruled Ledger band that would draw the lines for it.
 *
 * Example:
 *   <AppStatCard label="Active" :value="23" icon="i-lucide-circle-check" />
 *   <AppStatCard label="Overdue" :value="4" icon="i-lucide-clock" tone="danger" to="/tasks" />
 *   <AppStatCard label="Open" :value="0" icon="i-lucide-list" :failed="!!store.statisticsError" />
 */

import { entity, entityEdge, toneIcon } from '~~/layers/shared/theme/tokens'

type Variant = 'primary' | 'default' | 'secondary' | 'vertical'
type Tone = 'primary' | 'success' | 'warn' | 'danger' | 'info' | 'neutral'

interface Props {
  label: string
  value: number | string
  /** Iconify name, printed small before the label. */
  icon: string
  /** One short line under the figure — e.g. the unit of a sum ("people"). */
  note?: string
  /** Accepted for compatibility; Ledger's metric has one size. */
  variant?: Variant
  /** Semantic weight of the count: `danger` → alert ink, `warn` → flash ink. */
  tone?: Tone
  /** Entity palette classes (tokens.ts `entity`); their text ink colours the icon. */
  accent?: string
  /** Optional click target (navigates using NuxtLink). */
  to?: string
  /** Replaces the value with a Skeleton placeholder while true. */
  loading?: boolean
  /**
   * The statistics request failed: hatch the figure instead of printing a
   * number nobody established. Wins over `loading`, because the list pages
   * treat "statistics still null" as loading and a failed request leaves them
   * null — without this the skeleton would spin forever, or a `?? 0` fallback
   * would print a confident zero.
   */
  failed?: boolean
  /**
   * Given, the card is a toggle button (`aria-pressed`) that reports `click` —
   * a strip that filters the list below it. Left undefined, a plain cell.
   */
  pressed?: boolean
  /**
   * This card's slice of the whole, 0–1 (count / the lead card's total). Prints
   * a 3px rule under the figure filled to that width in the icon's colour. Left
   * undefined on cards that are not a part of the total (sums, ratios) and on
   * the lead card, whose figure IS the whole.
   */
}

const props = withDefaults(defineProps<Props>(), {
  variant: 'default',
  note: undefined,
  tone: undefined,
  accent: undefined,
  to: undefined,
  loading: false,
  failed: false,
  pressed: undefined,
})

/** A toggle card (`pressed` given) was activated. */
const emit = defineEmits<{ click: [] }>()

/**
 * The icon's ink. The entity
 * accent wins (the lead card names its module); otherwise a stated tone paints
 * the status colour the table's chip uses; a card with neither stays muted. The
 * accent's tint is dropped: a Ledger metric has no icon tile.
 */
/**
 * The lead card (the one naming its module through `accent`) carries a 3px top
 * edge in the module colour; status cards stay unedged so the row reads as one
 * module heading and its parts.
 */
const edgeClass = computed(() => {
  const key = (Object.keys(entity) as (keyof typeof entity)[]).find(k => entity[k] === props.accent)
  return key ? ['border-t-[3px]', entityEdge[key]] : []
})

const iconClass = computed(() => {
  if (props.accent) return props.accent.split(/\s+/).filter(c => !/(^|:)bg-/.test(c)).join(' ')
  return toneIcon[props.tone ?? 'neutral']
})


const metricTone = computed<'ink' | 'flash' | 'alert'>(() => {
  if (props.tone === 'danger') return 'alert'
  if (props.tone === 'warn') return 'flash'
  return 'ink'
})
</script>

<template>
  <LedgerMetric
    :label="label"
    :value="value"
    :note="note"
    :to="to"
    :loading="loading && !failed"
    :unknown="failed"
    :tone="metricTone"
    :icon="icon"
    :icon-class="iconClass"
    :pressed="pressed"
    class="border rule-hair"
    :class="edgeClass"
    @click="emit('click')"
  />
</template>
