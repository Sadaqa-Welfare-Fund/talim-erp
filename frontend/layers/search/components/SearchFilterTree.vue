<script setup lang="ts">
/**
 * SearchFilterTree — the filter builder on `/search` (AddFilter.dc.html /
 * Main.dc.html): "Show records that match [all filters | any filter]", one
 * row per condition ("Where / and / or · Field · condition · value chips"),
 * groups one level deep with their own all/any, a remove button on every row
 * and group, "+ Add filter" / "+ Add group" (one popover, opened for the main
 * filters or for a new group), and the whole tree "Reads as" one sentence.
 *
 * `v-model:filter` (SearchFilter | null): the page binds the store and applies
 * at once; the phone sheet binds a draft and applies on its own button.
 * Names for ids come from `useFilterLabels()`: what search has seen (facets,
 * popover picks), else the catalogue directory, else the id itself.
 *
 * `stacked` lays the rows out one field per line, for the phone sheet.
 */
import type { SearchEntityType, SearchFieldCondition, SearchFilter, SearchFilterValue } from '../types/search'
import { fieldLabel, operatorLabel } from '../constants/search-fields'
import { readsAs, valueLabel } from '../utils/filter-sentence'
import { countFieldConditions, MAX_FIELD_CONDITIONS, removeCondition, setMatch, type FilterTarget } from '../utils/filter-edit'
import { useSearchFieldsStore } from '../stores/useSearchFieldsStore'
import { useSearchStore } from '../stores/useSearchStore'
import { useFilterLabels } from '../composables/useFilterLabels'

const props = withDefaults(defineProps<{
  filter: SearchFilter | null
  types?: SearchEntityType[]
  stacked?: boolean
}>(), { types: () => [], stacked: false })

const emit = defineEmits<{ 'update:filter': [SearchFilter | null] }>()

const registry = useSearchFieldsStore()
const search = useSearchStore()
const labels = useFilterLabels()

onMounted(() => {
  void registry.ensureLoaded()
})

const label = (c: SearchFieldCondition, v: SearchFilterValue) => {
  const text = valueLabel(c.field, v, registry.response, labels.value)
  return text === 'me' ? 'Me' : text
}

const sentence = computed(() => readsAs(props.filter, registry.response, labels.value, props.types))
const full = computed(() => countFieldConditions(props.filter) >= MAX_FIELD_CONDITIONS)

const update = (next: SearchFilter | null) => emit('update:filter', next)
const remove = (i: number, j?: number) => update(removeCondition(props.filter, i, j))
function match(m: SearchFilter['match'], group?: number): void {
  if (props.filter) update(setMatch(props.filter, m, group))
}

const connector = (i: number, m: SearchFilter['match']) => (i === 0 ? 'Where' : m === 'all' ? 'and' : 'or')
const separator = (op: string) => (op === 'all' ? 'and' : 'or')

// ── Add filter / Add group ───────────────────────────────────────────────────

// One popover for both buttons, anchored on their row (no trigger: only the
// buttons open it, each saying where the condition goes).
const adding = ref(false)
const addTarget = ref<FilterTarget>('main')

function openAdd(target: FilterTarget): void {
  addTarget.value = target
  adding.value = true
}

function onApply(next: SearchFilter, names: Record<string, string>): void {
  search.rememberLabels(names)
  adding.value = false
  update(next)
}

const seg = 'px-3 py-1 text-xs font-semibold transition-colors'
const segOn = 'bg-primary-700 text-white dark:bg-primary-400 dark:text-surface-950'
const segOff = 'bg-surface-0 text-surface-700 hover:bg-surface-100 dark:bg-surface-800 dark:text-surface-300 dark:hover:bg-surface-700'
const conn = (i: number, m: SearchFilter['match']) => i === 0
  ? 'text-surface-500 dark:text-surface-400'
  : m === 'all'
    ? 'bg-surface-900 text-center text-white dark:bg-surface-100 dark:text-surface-950'
    : 'bg-primary-700 text-center text-white dark:bg-primary-400 dark:text-surface-950'
</script>

<template>
  <div class="flex flex-col gap-3">
    <div v-if="filter" class="flex flex-wrap items-center gap-2.5">
      <span class="text-sm text-surface-900 dark:text-surface-100">Show records that match</span>
      <div role="group" aria-label="How filters combine" class="inline-flex border border-surface-400 dark:border-surface-600">
        <button type="button" :aria-pressed="filter.match === 'all'" :class="[seg, filter.match === 'all' ? segOn : segOff]" @click="match('all')">all filters</button>
        <button type="button" :aria-pressed="filter.match === 'any'" :class="[seg, filter.match === 'any' ? segOn : segOff]" @click="match('any')">any filter</button>
      </div>
    </div>

    <ol v-if="filter" class="flex flex-col">
      <li
        v-for="(c, i) in filter.conditions"
        :key="i"
        class="flex gap-2.5 border-t border-surface-200 py-2 text-body dark:border-surface-800"
        :class="'group' in c ? 'items-start' : 'items-center'"
      >
        <span class="w-12 flex-none py-0.5 text-xs font-semibold" :class="conn(i, filter.match)" :aria-hidden="'group' in c ? undefined : 'true'">{{ connector(i, filter.match) }}</span>

        <!-- A group: its own all/any and rows, one level deep. -->
        <div
          v-if="'group' in c"
          data-testid="filter-group"
          class="min-w-0 flex-1 border-l-2 border-primary-600 bg-primary-50/60 px-3 py-1.5 dark:border-primary-400 dark:bg-primary-950/30"
        >
          <div class="flex flex-wrap items-center gap-2 pb-1 text-body text-surface-600 dark:text-surface-300">
            <span>Group: match</span>
            <div role="group" aria-label="How this group combines" class="inline-flex border border-surface-400 dark:border-surface-600">
              <button type="button" :aria-pressed="c.group.match === 'all'" :class="[seg, c.group.match === 'all' ? segOn : segOff]" @click="match('all', i)">all</button>
              <button type="button" :aria-pressed="c.group.match === 'any'" :class="[seg, c.group.match === 'any' ? segOn : segOff]" @click="match('any', i)">any</button>
            </div>
          </div>
          <template v-for="(g, j) in c.group.conditions" :key="j">
            <div
              v-if="'field' in g"
              data-testid="filter-row"
              class="flex flex-wrap items-center gap-2.5 border-t border-surface-200/60 py-1.5 dark:border-surface-800/60"
            >
              <span class="w-12 flex-none py-0.5 text-xs font-semibold" :class="conn(j, c.group.match)">{{ connector(j, c.group.match) }}</span>
              <span class="min-w-18 font-semibold">{{ fieldLabel(g.field) }}</span>
              <span class="text-surface-500 dark:text-surface-400">{{ operatorLabel(g.operator) }}</span>
              <span class="inline-flex flex-wrap items-center gap-1.5" :class="stacked ? 'basis-full' : ''">
                <template v-for="(v, k) in g.values" :key="k">
                  <span v-if="k > 0" class="text-xs text-surface-500 dark:text-surface-400">{{ separator(g.operator) }}</span>
                  <span class="bg-surface-100 px-2 py-0.5 text-surface-900 dark:bg-surface-800 dark:text-surface-100">{{ label(g, v) }}</span>
                </template>
              </span>
              <UButton
                icon="i-lucide-x"
                variant="ghost"
                color="neutral"
                size="xs"
                class="ml-auto"
                :aria-label="`Remove ${fieldLabel(g.field).toLowerCase()} filter`"
                @click="remove(i, j)"
              />
            </div>
          </template>
        </div>

        <!-- A field condition. -->
        <div v-else data-testid="filter-row" class="flex min-w-0 flex-1 flex-wrap items-center gap-2.5">
          <span class="sr-only">{{ connector(i, filter.match) }}</span>
          <span class="min-w-18 font-semibold">{{ fieldLabel(c.field) }}</span>
          <span class="text-surface-500 dark:text-surface-400">{{ operatorLabel(c.operator) }}</span>
          <span class="inline-flex flex-wrap items-center gap-1.5" :class="stacked ? 'basis-full' : ''">
            <template v-for="(v, k) in c.values" :key="k">
              <span v-if="k > 0" class="text-xs text-surface-500 dark:text-surface-400">{{ separator(c.operator) }}</span>
              <span class="bg-surface-100 px-2 py-0.5 text-surface-900 dark:bg-surface-800 dark:text-surface-100">{{ label(c, v) }}</span>
            </template>
          </span>
        </div>

        <UButton
          icon="i-lucide-x"
          variant="ghost"
          color="neutral"
          size="xs"
          :aria-label="'group' in c ? 'Remove group' : `Remove ${fieldLabel(c.field).toLowerCase()} filter`"
          @click="remove(i)"
        />
      </li>
    </ol>

    <UPopover v-model:open="adding" :content="{ align: 'start', side: 'bottom' }">
      <template #anchor>
        <div class="flex flex-wrap items-center gap-2">
          <UButton
            data-testid="filter-add"
            icon="i-lucide-plus"
            color="neutral"
            variant="outline"
            size="sm"
            label="Add filter"
            :disabled="full"
            :aria-expanded="adding && addTarget === 'main'"
            @click="openAdd('main')"
          />
          <UButton
            data-testid="filter-add-group"
            icon="i-lucide-plus"
            color="neutral"
            variant="outline"
            size="sm"
            label="Add group"
            :disabled="full"
            :aria-expanded="adding && addTarget === 'new'"
            @click="openAdd('new')"
          />
          <span v-if="!stacked" class="ml-2 text-xs text-surface-500 dark:text-surface-400">
            Several values in one filter: any of them. Need an “or” between different fields? Add a group.
          </span>
        </div>
      </template>
      <template #content>
        <SearchAddFilterPopover
          :key="String(addTarget)"
          :filter="filter"
          :types="types"
          :initial-target="addTarget"
          @apply="onApply"
          @cancel="adding = false"
        />
      </template>
    </UPopover>

    <div v-if="sentence" data-testid="filter-reads-as" class="bg-surface-100 px-3 py-2.5 text-body text-surface-700 dark:bg-surface-800/60 dark:text-surface-300">
      <span class="mr-2 text-2xs font-semibold uppercase tracking-widest text-surface-500 dark:text-surface-400">Reads as</span>
      {{ sentence }}
    </div>
  </div>
</template>
