<!-- Copied from sadaqa_erp/frontends/erp-web/layers/shared/components/ledger/LedgerTally.vue @ be50a83a (2026-09-29); sadaqa evolves it independently. -->
<script setup lang="ts">
import { isZeroFigure } from '../../utils/ledgerFigure'

/**
 * LedgerTally — one entry in the quiet second band.
 *
 * The dashboard this replaced ran two rows of near-identical tiles, so eight
 * numbers arrived at the same volume and none of them led. These are the
 * roll-call counts an admin checks occasionally, not the ones they open the
 * page for, and they are built to be *scanned past*: label and figure on one
 * baseline, figure a third the size of the band above, no note.
 *
 * The rank has to be visible without reading, which is why this is a
 * different shape rather than the same tile at a smaller size.
 */
interface Props {
  label: string
  value: number | string
  to?: string
  loading?: boolean
  unknown?: boolean
}

const props = withDefaults(defineProps<Props>(), {
  // Explicit undefined default satisfies sadaqa's vue/require-default-prop lint.
  to: undefined,
  loading: false,
  unknown: false,
})

/**
 * Shared with LedgerMetric so a ratio is judged the same way in both bands.
 * The local `=== '0'` this replaced missed "0 / 0", which then printed at full
 * ink one row under an identical, correctly set-back figure.
 */
// talim divergence: the zero ink is surface-400 / dark 500 (3:1+), not the
// rule colour, as in LedgerMetric.
const isZero = computed(() => !props.unknown && isZeroFigure(props.value))

const Wrapper = computed(() => (props.to ? resolveComponent('NuxtLink') : 'div'))
</script>

<template>
  <component
    :is="Wrapper"
    :to="to"
    class="ledger-cell flex items-baseline justify-between gap-3 no-underline px-4 py-3"
    :class="to ? 'ledger-cell-link group' : ''"
  >
    <span
      class="ledger-label text-surface-500 dark:text-surface-400 min-w-0 transition-colors"
      :class="to ? 'group-hover:text-primary-700 dark:group-hover:text-primary-400' : ''"
    >{{ label }}</span>

    <USkeleton v-if="loading" class="shrink-0" style="height:1.1rem;width:1.75rem" />
    <span
      v-else-if="unknown"
      class="ledger-hatch block h-4 w-7 shrink-0"
      role="img"
      aria-label="Not available"
    />
    <span
      v-else
      class="ledger-figure text-fig-sm shrink-0"
      :class="isZero ? 'text-surface-400 dark:text-surface-500' : 'text-surface-900 dark:text-surface-100'"
    >{{ value }}</span>
  </component>
</template>