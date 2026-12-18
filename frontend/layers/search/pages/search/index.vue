<script setup lang="ts">
/**
 * /search — every record the reader may open, in one ranked, paged list
 * (Main.dc.html): a "Search for" field, the filter tree, the facets beside
 * the results, and the state in the URL (`q`, `types`, `sort`, `page`,
 * `filter`), so a reload or a pasted link lands on the same results.
 *
 * Typing searches again 300 ms after the last keystroke (Enter at once),
 * always from the first page. Without a query the page browses: every
 * readable record, most recently updated first.
 *
 * BELOW md (MobileResults.dc.html) the search bar sticks to the top, the tree
 * and the facets give way to one filters row opening `SearchFiltersSheet`,
 * the type chips scroll sideways and the rows go compact.
 */
import { searchPageGuard } from '../../composables/useCanSearch'
import { useSearchUrlSync } from '../../composables/useSearchUrlSync'
import { useSearchStore } from '../../stores/useSearchStore'
import { QUICK_MAX_LENGTH } from '../../stores/useQuickSearchStore'

definePageMeta({
  title: 'Search',
  subtitle: 'Every record you have access to',
  layout: 'dashboard',
  middleware: searchPageGuard,
})

/** Quiet time after the last keystroke before the page asks again. */
const TYPING_DEBOUNCE_MS = 300

const store = useSearchStore()
const sync = useSearchUrlSync()
const phone = useMediaQuery('(max-width: 767.98px)')

let timer: ReturnType<typeof setTimeout> | null = null
function cancelTyping(): void {
  if (timer) clearTimeout(timer)
  timer = null
}

function onInput(e: Event): void {
  store.q = (e.target as HTMLInputElement).value
  cancelTyping()
  timer = setTimeout(() => {
    timer = null
    void store.applyFilters()
  }, TYPING_DEBOUNCE_MS)
}

function onEnter(e: KeyboardEvent): void {
  if (e.isComposing) return
  cancelTyping()
  void store.applyFilters()
}

function clearQuery(): void {
  cancelTyping()
  store.q = ''
  void store.applyFilters()
}

onMounted(() => {
  void sync.load()
})
onBeforeUnmount(cancelTyping)
</script>

<template>
  <section class="flex flex-col" :class="phone ? 'gap-4' : 'gap-6'">
    <!-- The query sheet: what to search for, and how to filter it. -->
    <div
      data-testid="search-bar"
      class="flex flex-col gap-3 bg-surface-0 dark:bg-surface-800"
      :class="phone
        ? 'sticky top-0 z-10 -mx-5 border-b border-surface-200 px-5 pt-3 pb-3 sm:-mx-8 sm:px-8 dark:border-surface-700'
        : 'border border-surface-200 px-5 py-5 dark:border-surface-700'"
    >
      <label
        for="search-q"
        class="text-2xs font-semibold uppercase tracking-widest text-surface-500 dark:text-surface-400"
        :class="phone ? 'sr-only' : ''"
      >Search for</label>
      <div class="flex items-center gap-3 border-b-2 border-surface-900 pb-2 dark:border-surface-100">
        <UIcon name="i-lucide-search" class="size-5 flex-none text-surface-500 dark:text-surface-400" />
        <input
          id="search-q"
          :value="store.q"
          type="search"
          :maxlength="QUICK_MAX_LENGTH"
          autocomplete="off"
          spellcheck="false"
          placeholder="Words, a code, a name…"
          class="min-w-0 flex-1 bg-transparent font-display font-semibold text-surface-900 outline-none placeholder:text-dimmed dark:text-surface-100"
          :class="phone ? 'text-lead' : 'text-fig-sm'"
          @input="onInput"
          @keydown.enter="onEnter"
        >
        <UButton
          v-if="store.q"
          icon="i-lucide-x"
          variant="ghost"
          color="neutral"
          aria-label="Clear the search"
          :class="phone ? 'size-11 justify-center' : ''"
          @click="clearQuery"
        />
      </div>

      <SearchFiltersSheet v-if="phone" />
      <SearchFilterTree
        v-else
        :filter="store.filter"
        :types="store.types"
        @update:filter="store.setFilter"
      />
    </div>

    <SearchResults v-if="phone" compact />
    <div v-else class="flex flex-wrap items-start gap-8">
      <SearchFacets class="w-full max-w-64 flex-[1_1_13rem]" />
      <SearchResults class="flex-[999_1_32rem]" />
    </div>
  </section>
</template>
