<script setup lang="ts">
/**
 * CompositionRing — a SMALL CLOSED SET asked as a composition.
 *
 * "What is this made of" in one glance: partner types, preferred channels, file
 * formats. Fine at four members or fewer with the legend beside it; a ring is a
 * poor instrument for precise comparison, which is why the legend is not
 * optional and why **every member prints its count**. A slice is a comparison,
 * never a figure.
 *
 * It is NOT used for anything ordered — a lifecycle goes to `StatusFunnel`, a
 * severity scale to a polar, an open axis to ranked bars. A ring destroys order
 * by construction, so it is only ever given data whose order carries nothing.
 *
 * The hairline gap between segments is the card's own surface, so the ring reads
 * as separate parts rather than as one band with hue changes.
 */
import type { StatusBucket } from '~~/layers/shared/types/statistics'

const props = withDefaults(defineProps<{
  buckets: StatusBucket[]
  /** Members past this fold into one muted "other" rather than inventing hues. */
  cap?: number
  emptyText?: string
}>(), {
  cap: 5,
  emptyText: 'Nothing recorded yet',
})

const { categorical, muted, surface, baseOptions } = useChartTheme()

/** Zero members are dropped from the RING only — a zero slice is not drawable. */
const drawable = computed(() => props.buckets.filter((b) => b.count > 0))

const shown = computed(() => drawable.value.slice(0, props.cap))
const rest = computed(() => drawable.value.slice(props.cap))
const restTotal = computed(() => rest.value.reduce((n, b) => n + b.count, 0))

/**
 * Legend entries keep EVERY bucket, zeros included, even though the ring drops
 * them: a member at zero is a measurement, and the reader should see that the
 * category exists and is empty rather than wonder whether it was omitted.
 */
const legend = computed(() => {
  const head = shown.value.map((b, i) => ({
    id: b.id,
    name: b.name,
    count: b.count,
    colour: categorical.value[i % categorical.value.length]!,
  }))
  const tail = restTotal.value > 0
    ? [{ id: '__rest', name: `${rest.value.length} more`, count: restTotal.value, colour: muted.value }]
    : []
  const zeros = props.buckets
    .filter((b) => b.count === 0)
    .map((b) => ({ id: b.id, name: b.name, count: 0, colour: muted.value }))
  return [...head, ...tail, ...zeros]
})

const data = computed(() => ({
  labels: [...shown.value.map((b) => b.name), ...(restTotal.value ? ['Other'] : [])],
  datasets: [{
    data: [...shown.value.map((b) => b.count), ...(restTotal.value ? [restTotal.value] : [])],
    backgroundColor: [
      ...shown.value.map((_, i) => categorical.value[i % categorical.value.length]!),
      ...(restTotal.value ? [muted.value] : []),
    ],
    borderColor: surface.value,
    borderWidth: 2,
  }],
}))

const options = computed(() => ({ ...baseOptions.value, cutout: '62%' }))
</script>

<template>
  <p v-if="!drawable.length" class="text-[13px] text-surface-400">{{ emptyText }}</p>

  <div v-else class="flex items-center gap-4">
    <div class="h-[112px] w-[112px] shrink-0">
      <AppChart type="doughnut" :data="data" :options="options" class="h-full w-full" />
    </div>

    <!-- The legend is the figure. The ring is only the comparison. -->
    <ul class="min-w-0 flex-1 space-y-1">
      <li v-for="item in legend" :key="item.id" class="flex items-center gap-2 text-xs">
        <span class="h-2 w-2 shrink-0 rounded-full ledger-round" :style="{ backgroundColor: item.colour }" />
        <span class="min-w-0 flex-1 truncate text-surface-600 dark:text-surface-400">{{ item.name }}</span>
        <span class="shrink-0 font-semibold tabular-nums text-surface-900 dark:text-surface-100">{{ item.count }}</span>
      </li>
    </ul>
  </div>
</template>
