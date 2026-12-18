<script setup lang="ts">
/**
 * SearchResults — the results column of `/search` (Main.dc.html): a heading
 * with the total and the sort, the type chips ("All N" plus each type's count
 * from `facets.types`, which ignores the selection, so the chips never shrink
 * when one is picked), the ignored-types notice, the rows and the pager.
 *
 * ONE PAGED LIST, NOT GROUPS PER TYPE. The canvas groups by type, but
 * `POST /search` ranks one list across the selected types; grouping a page of
 * it would split a ranking. Each row carries its module dot instead, and the
 * chips narrow by type.
 *
 * A failed read is printed as failed (never "no records"); an empty answer to
 * a query or filter says nothing matched; an empty browse says there is
 * nothing yet.
 */
import { SEARCH_ENTITY_TYPES, type SearchEntityType, type SearchSort } from '../types/search'
import { SEARCH_ENTITY_META, searchEntityMeta } from '../constants/search-entities'
import { useSearchStore } from '../stores/useSearchStore'

const props = withDefaults(defineProps<{ compact?: boolean }>(), { compact: false })

const store = useSearchStore()
const { canRead } = useSrmAccess()

const ROWS_PER_PAGE = [10, 20, 50, 100]

const typeCount = (t: SearchEntityType) => store.facets?.types.find(f => f.key === t)?.count ?? 0
const allCount = computed(() => store.facets?.types.reduce((n, f) => n + f.count, 0) ?? 0)

/** Readable types that answered, plus any selected one (so it can be unpicked). */
const chipTypes = computed(() =>
  SEARCH_ENTITY_TYPES.filter(t =>
    canRead(SEARCH_ENTITY_META[t].resource!) && (typeCount(t) > 0 || store.types.includes(t))),
)

function toggleType(t: SearchEntityType): void {
  const next = store.types.includes(t) ? store.types.filter(x => x !== t) : [...store.types, t]
  void store.setTypes(SEARCH_ENTITY_TYPES.filter(x => next.includes(x)))
}

const ignoredNotice = computed(() => {
  const names = store.ignoredTypes.map(t => searchEntityMeta(t).plural)
  if (!names.length) return null
  const list = names.length === 1 ? names[0] : `${names.slice(0, -1).join(', ')} and ${names.at(-1)}`
  return `${list} hidden: no access`
})

const heading = computed(() => {
  const n = store.totalCount
  const noun = n === 1 ? 'record' : 'records'
  if (store.hasQuery || store.filter) return `${n} ${noun} ${n === 1 ? 'matches' : 'match'}`
  return `${n} ${noun}`
})
const subheading = computed(() => {
  if (store.types.length) return `Showing ${store.types.map(t => SEARCH_ENTITY_META[t].plural.toLowerCase()).join(' and ')}`
  return store.hasQuery || store.filter ? null : 'Every record you can open, most recently updated first'
})

function onSort(e: Event): void {
  void store.setSort((e.target as HTMLSelectElement).value as SearchSort)
}

function onPage(e: { page: number, rows: number }): void {
  void store.setPage({ pageNumber: e.page + 1, pageSize: e.rows })
}

const chipBase = 'inline-flex flex-none items-center gap-1.5 border font-medium tabular-nums transition-colors'
const chipSize = computed(() => props.compact ? 'h-9 px-3 text-body' : 'px-2.5 py-1 text-xs')
const chipOff = 'border-surface-300 bg-surface-0 text-surface-700 hover:border-surface-500 dark:border-surface-700 dark:bg-surface-800 dark:text-surface-300'
const chipOn = 'border-primary-600 bg-primary-50 text-primary-800 dark:border-primary-400 dark:bg-primary-950/40 dark:text-primary-200'
</script>

<template>
  <section aria-label="Results" class="flex min-w-0 flex-col gap-4">
    <div class="flex flex-wrap items-baseline gap-x-3 gap-y-1">
      <h2 class="font-display text-head-sm font-bold leading-tight text-surface-900 dark:text-surface-100" aria-live="polite">
        {{ store.answered ? heading : 'Searching…' }}
      </h2>
      <span v-if="subheading" class="text-body text-surface-500 dark:text-surface-400">{{ subheading }}</span>
      <span class="flex-1" />
      <label v-if="!compact" for="search-sort" class="text-2xs font-semibold uppercase tracking-widest text-surface-500 dark:text-surface-400">Sort</label>
      <span class="relative inline-flex items-center">
        <select
          id="search-sort"
          data-testid="search-sort"
          :value="store.effectiveSort"
          :aria-label="compact ? 'Sort' : undefined"
          class="appearance-none border border-surface-300 bg-surface-0 py-1.5 pr-9 pl-2.5 text-body text-surface-900 dark:border-surface-700 dark:bg-surface-800 dark:text-surface-100"
          @change="onSort"
        >
          <option value="relevance" :disabled="!store.canSortByRelevance">Best match</option>
          <option value="updated">Recently updated</option>
        </select>
        <UIcon name="i-lucide-chevron-down" class="pointer-events-none absolute right-2.5 size-4 text-surface-500 dark:text-surface-400" aria-hidden="true" />
      </span>
    </div>

    <div
      v-if="store.answered && chipTypes.length"
      data-testid="search-type-chips"
      role="group"
      aria-label="Record types"
      class="flex items-center gap-1.5"
      :class="compact ? '-mx-5 overflow-x-auto px-5 sm:-mx-8 sm:px-8 [scrollbar-width:none] [&::-webkit-scrollbar]:hidden' : 'flex-wrap'"
    >
      <button
        type="button"
        :aria-pressed="store.types.length === 0"
        :class="[chipBase, chipSize, store.types.length === 0 ? chipOn : chipOff]"
        @click="store.setTypes([])"
      >
        All {{ allCount }}
      </button>
      <button
        v-for="t in chipTypes"
        :key="t"
        type="button"
        :aria-pressed="store.types.includes(t)"
        :class="[chipBase, chipSize, store.types.includes(t) ? chipOn : chipOff]"
        @click="toggleType(t)"
      >
        <span class="size-2.5 flex-none" :class="SEARCH_ENTITY_META[t].dot" aria-hidden="true" />
        {{ SEARCH_ENTITY_META[t].plural }} {{ typeCount(t) }}
      </button>
    </div>

    <p v-if="ignoredNotice" data-testid="search-ignored" class="text-xs text-surface-500 dark:text-surface-400">{{ ignoredNotice }}</p>

    <div v-if="store.loading && !store.answered" class="flex justify-center py-16">
      <UIcon name="i-lucide-loader-circle" class="animate-spin text-2xl text-surface-400" />
    </div>

    <AppFailedState
      v-else-if="store.failed && !store.items.length"
      title="Search could not be loaded"
      :retrying="store.loading"
      @retry="store.fetch()"
    />

    <AppEmptyState
      v-else-if="!store.items.length && store.hasActiveFilters"
      icon="i-lucide-search-x"
      title="No records match"
      subtitle="Try fewer words, another record type, or remove a filter."
    />
    <AppEmptyState
      v-else-if="!store.items.length"
      icon="i-lucide-search"
      title="No records yet"
      subtitle="Partners, contacts, campaigns, projects, tasks, notes and documents appear here once they are created."
    />

    <template v-else>
      <ol class="border border-surface-200 bg-surface-0 px-4 dark:border-surface-700 dark:bg-surface-800" :class="store.loading ? 'opacity-60' : ''">
        <li
          v-for="hit in store.items"
          :key="`${hit.entityType}-${hit.entityId}`"
          class="border-b border-surface-200 last:border-b-0 dark:border-surface-700"
        >
          <SearchResultRow :hit="hit" :q="store.q" :compact="compact" />
        </li>
      </ol>
      <AppPager
        v-if="store.totalCount > ROWS_PER_PAGE[0]!"
        :page="store.pageNumber"
        :rows="store.pageSize"
        :total-records="store.pageableCount"
        :rows-per-page-options="compact ? undefined : ROWS_PER_PAGE"
        @page="onPage"
      />
      <p v-if="store.totalCount > store.pageableCount" class="text-xs text-surface-500 dark:text-surface-400">
        Showing the first {{ store.pageableCount }} of {{ store.totalCount }}. Refine the search to reach the rest.
      </p>
    </template>
  </section>
</template>
