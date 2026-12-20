<script setup lang="ts">
/**
 * SearchFiltersSheet — `/search`'s filters on a phone (MobileFilters.dc.html).
 *
 * The trigger is a full-width row under the search field naming what is
 * applied ("2 filters, match all" over the "Reads as" sentence), or "Add
 * filters". It opens a bottom sheet holding the same tree editor, stacked.
 *
 * A DRAFT, like the notes sheet: edits stay in the sheet until "Show records"
 * applies them with one fetch (first page); "Clear all" empties the draft;
 * closing any other way throws the draft out.
 */
import type { SearchFilter } from '../types/search'
import { countFieldConditions } from '../utils/filter-edit'
import { readsAs } from '../utils/filter-sentence'
import { useFilterLabels } from '../composables/useFilterLabels'
import { useSearchFieldsStore } from '../stores/useSearchFieldsStore'
import { useSearchStore } from '../stores/useSearchStore'

const store = useSearchStore()
const registry = useSearchFieldsStore()
const labels = useFilterLabels()

onMounted(() => {
  void registry.ensureLoaded()
})

const open = ref(false)
const draft = ref<SearchFilter | null>(null)

watch(open, (isOpen) => {
  if (isOpen) draft.value = store.filter ? structuredClone(toRaw(store.filter)) : null
})

const count = computed(() => countFieldConditions(store.filter))
const title = computed(() => count.value
  ? `${count.value} ${count.value === 1 ? 'filter' : 'filters'}, match ${store.filter!.match}`
  : 'Add filters')
const sentence = computed(() => readsAs(store.filter, registry.response, labels.value))

async function apply(): Promise<void> {
  open.value = false
  await store.setFilter(draft.value)
}
</script>

<template>
  <USlideover v-model:open="open" side="bottom" title="Filters" :ui="{ content: 'max-h-[90dvh]' }">
    <button
      type="button"
      data-testid="search-filters-trigger"
      aria-haspopup="dialog"
      class="flex min-h-12 w-full items-center gap-2.5 border px-3 py-1.5 text-left md:hidden"
      :class="count
        ? 'border-surface-900 bg-primary-50 dark:border-surface-100 dark:bg-primary-950/40'
        : 'border-surface-300 bg-surface-0 dark:border-surface-700 dark:bg-surface-800'"
      @click="open = true"
    >
      <UIcon name="i-lucide-sliders-horizontal" class="size-5 flex-none text-surface-700 dark:text-surface-300" aria-hidden="true" />
      <span class="min-w-0 flex-1 text-body leading-snug">
        <b class="block font-semibold text-surface-900 dark:text-surface-100">{{ title }}</b>
        <span v-if="sentence" class="line-clamp-2 text-surface-600 dark:text-surface-300">{{ sentence }}</span>
      </span>
      <UIcon name="i-lucide-chevron-right" class="size-4 flex-none text-surface-500" aria-hidden="true" />
    </button>

    <template #body>
      <SearchFilterTree v-model:filter="draft" :types="store.types" stacked />
    </template>

    <template #footer>
      <div class="flex w-full gap-2 pb-[env(safe-area-inset-bottom)]">
        <UButton
          data-testid="search-filters-clear"
          color="neutral"
          variant="outline"
          size="lg"
          label="Clear all"
          class="justify-center"
          @click="draft = null"
        />
        <UButton data-testid="search-filters-apply" block size="lg" label="Show records" class="flex-1" @click="apply" />
      </div>
    </template>
  </USlideover>
</template>
