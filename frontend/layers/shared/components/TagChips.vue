<script setup lang="ts">
/**
 * The tags a record was filed under, as small neutral chips. One component for every place that lists
 * them (note entries, document rows, the document dialog) so the chip looks the same everywhere.
 *
 * `max` caps the chips for dense rows: the first `max` show, the rest collapse into a `+N` chip whose
 * `title` names them. Renders nothing when there are no tags.
 */
import type { CatalogueItem } from '~~/layers/shared/types/catalogue'

const props = defineProps<{
  tags: CatalogueItem[] | null | undefined
  max?: number
}>()

const all = computed(() => props.tags ?? [])
const shown = computed(() => (props.max === undefined ? all.value : all.value.slice(0, props.max)))
const hidden = computed(() => all.value.slice(shown.value.length))
</script>

<template>
  <div v-if="all.length" data-testid="tag-chips" class="flex flex-wrap gap-1">
    <span
      v-for="tag in shown"
      :key="tag.id"
      data-testid="tag-chip"
      class="inline-flex items-center gap-1 bg-surface-100 px-2 py-0.5 text-2xs font-medium text-surface-600 dark:bg-surface-700 dark:text-surface-300"
    >
      <UIcon name="i-lucide-tag" class="text-[10px]" />
      {{ tag.name }}
    </span>
    <span
      v-if="hidden.length"
      data-testid="tag-chips-more"
      :title="hidden.map(t => t.name).join(', ')"
      class="inline-flex items-center bg-surface-100 px-2 py-0.5 text-2xs font-medium text-surface-500 dark:bg-surface-700 dark:text-surface-400"
    >+{{ hidden.length }}</span>
  </div>
</template>
