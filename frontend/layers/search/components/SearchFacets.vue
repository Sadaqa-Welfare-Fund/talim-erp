<script setup lang="ts">
/**
 * SearchFacets — "Refine results" beside the list (Main.dc.html): the top-10
 * buckets per facet the answer carries, each with its count. Ticking a bucket
 * adds "and <field> is <value>" to the filter tree (joining that field's
 * existing condition, so two tags read "tag is A or B"); unticking takes it out.
 *
 * Status appears only when exactly one type is selected (the backend sends it
 * then), and its values are qualified `Type:Status`, so the condition keeps
 * its meaning if the type selection is cleared later.
 *
 * A bucket the filter cannot take (an "any" tree that already holds a group,
 * or the 20-condition / 50-value limits) is disabled rather than refused.
 */
import type { SearchFilterValue } from '../types/search'
import { useSearchStore } from '../stores/useSearchStore'

const store = useSearchStore()

interface Bucket { value: string, label: string, count: number }
interface Facet { field: string, label: string, buckets: Bucket[] }

const facets = computed<Facet[]>(() => {
  const f = store.facets
  if (!f) return []
  const out: Facet[] = []
  const statusType = store.types.length === 1 ? store.types[0] : null
  if (f.status?.length && statusType) {
    out.push({ field: 'status', label: 'Status', buckets: f.status.map(b => ({ value: `${statusType}:${b.key}`, label: b.displayName, count: b.count })) })
  }
  const ref = (field: string, label: string, list: { id: string, name: string, count: number }[]) => {
    if (list.length) out.push({ field, label, buckets: list.map(b => ({ value: b.id, label: b.name, count: b.count })) })
  }
  ref('tag', 'Tag', f.tags)
  ref('country', 'Country', f.countries)
  ref('responsible', 'Responsible', f.responsible)
  return out
})

const on = (field: string, value: SearchFilterValue) => store.isFacetOn(field, value)
</script>

<template>
  <aside aria-label="Refine results" class="flex flex-col self-start border border-surface-200 bg-surface-0 px-4 pt-4 pb-1 empty:hidden dark:border-surface-700 dark:bg-surface-800">
    <p v-if="facets.length" class="pb-3 text-xs text-surface-500 dark:text-surface-400">
      Ticking a box here adds it to the filters.
    </p>
    <div
      v-for="(facet, i) in facets"
      :key="facet.field"
      role="group"
      :aria-label="facet.label"
      class="flex flex-col gap-0.5 py-3"
      :class="i === 0 ? 'border-t-2 border-surface-900 dark:border-surface-100' : 'border-t border-surface-200 dark:border-surface-800'"
    >
      <div class="pb-1.5 text-2xs font-semibold uppercase tracking-widest text-surface-500 dark:text-surface-400" aria-hidden="true">
        {{ facet.label }}
      </div>
      <label
        v-for="b in facet.buckets"
        :key="b.value"
        class="flex min-h-8 items-center gap-2.5 text-body text-surface-900 dark:text-surface-100"
        :class="store.canToggleFacet(facet.field, b.value) ? 'cursor-pointer' : 'opacity-50'"
      >
        <input
          type="checkbox"
          class="size-4 flex-none accent-primary-700"
          :checked="on(facet.field, b.value)"
          :disabled="!store.canToggleFacet(facet.field, b.value)"
          @change="store.toggleFacet(facet.field, b.value)"
        >
        <span class="min-w-0 flex-1 truncate">{{ b.label }}</span>
        <span class="tabular-nums text-surface-500 dark:text-surface-400">{{ b.count }}</span>
      </label>
    </div>
  </aside>
</template>
