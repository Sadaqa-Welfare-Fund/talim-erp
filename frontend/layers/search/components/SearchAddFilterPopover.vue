<script setup lang="ts">
/**
 * SearchAddFilterPopover — the body of "+ Add filter" (AddFilter.dc.html):
 * three columns, Field → Condition → Values, a "find a field" box, "Add to"
 * (the main filters, an existing group or a new group), a warning when a field
 * that only some record types have is added where it narrows ("all"), and
 * Cancel / Add filter. It emits the WHOLE next filter (`apply`) with the names
 * of the ids it picked, so the caller only replaces its model.
 *
 * FIELDS come from `/search/fields`, kept to what this reader can use: a field
 * must apply to a readable type; catalogue fields need `catalogues` read (the
 * directory is not readable otherwise); an entity field needs read on its type.
 * Fields every type in scope has are grouped apart from narrower ones, which
 * carry their types as a hint. Scope = the selected types, else every
 * readable type.
 *
 * VALUE EDITORS by kind, each emitting the wire shape:
 * - status: the scope's statuses; a name several types share is offered per
 *   type and sent qualified (`Projects:Draft`), a unique one unqualified;
 * - enum: the registry's keys; catalogue: catalogue ids (per type for
 *   `recordType`); boolean: a JSON boolean; date: `yyyy-MM-dd` (two for
 *   between); entity: record ids, found through `/search/quick` limited to
 *   that type;
 * - user: "Me" (`me`) and the people the current answer's responsible facet
 *   names. Ruling: the identity `UserPicker` is not used — it needs
 *   `authz.read`, which SRM readers usually lack, and emits an id without a
 *   name for the filter row.
 *
 * LIMITS mirror the backend: 20 field conditions in the tree, 50 values per
 * condition, one level of groups (a new group is only ever top-level).
 */
import type { CatalogueKey } from '~~/layers/shared/types/catalogue'
import { SEARCH_ENTITY_TYPES, type QuickSearchResponse, type SearchEntityType, type SearchField, type SearchFilter, type SearchFilterValue } from '../types/search'
import { SEARCH_ENTITY_META, searchEntityMeta } from '../constants/search-entities'
import { SEARCH_CATALOGUE_KEYS, fieldLabel, operatorLabel, valueArity } from '../constants/search-fields'
import { SEARCH_ROUTES } from '../constants/search-routes'
import { addCondition, countFieldConditions, MAX_FIELD_CONDITIONS, MAX_VALUES, type FilterTarget } from '../utils/filter-edit'
import { isQuickSearchable } from '../stores/useQuickSearchStore'
import { useSearchFieldsStore } from '../stores/useSearchFieldsStore'
import { useSearchStore } from '../stores/useSearchStore'

const props = withDefaults(defineProps<{
  filter: SearchFilter | null
  /** The page's selected types; empty = every readable type. */
  types?: SearchEntityType[]
  initialTarget?: FilterTarget
}>(), { types: () => [], initialTarget: 'main' })

const emit = defineEmits<{
  apply: [filter: SearchFilter, labels: Record<string, string>]
  cancel: []
}>()

const registry = useSearchFieldsStore()
const search = useSearchStore()
const catalogues = useCataloguesStore()
const { canRead } = useSrmAccess()

const readable = computed(() => SEARCH_ENTITY_TYPES.filter(t => canRead(SEARCH_ENTITY_META[t].resource!)))
const scope = computed<SearchEntityType[]>(() => props.types.length ? props.types : readable.value)
const plurals = (types: readonly string[]) => types.map(t => searchEntityMeta(t).plural)

// ── 1. Field ─────────────────────────────────────────────────────────────────

const find = ref('')

function usable(f: SearchField): boolean {
  if (!f.applicableTypes.some(t => readable.value.includes(t))) return false
  if (f.valueSource.kind === 'catalogue' && !canRead('catalogues')) return false
  if (f.valueSource.kind === 'entity') {
    const res = f.valueSource.entityType ? SEARCH_ENTITY_META[f.valueSource.entityType]?.resource : null
    if (!res || !canRead(res)) return false
  }
  return true
}

const fields = computed(() => {
  const needle = find.value.trim().toLowerCase()
  return registry.fields.filter(f => usable(f) && (!needle || fieldLabel(f.name).toLowerCase().includes(needle)))
})
const appliesToScope = (f: SearchField) => scope.value.every(t => f.applicableTypes.includes(t))
const fieldGroups = computed(() => [
  { label: 'Every record type', fields: fields.value.filter(appliesToScope) },
  { label: 'Some record types', fields: fields.value.filter(f => !appliesToScope(f)) },
].filter(g => g.fields.length))
const fieldHint = (f: SearchField) => plurals(f.applicableTypes.filter(t => readable.value.includes(t))).join(', ')

const fieldName = ref<string | null>(null)
const field = computed(() => (fieldName.value ? registry.field(fieldName.value) ?? null : null))
const operator = ref<string | null>(null)
const values = ref<SearchFilterValue[]>([])
const picked = ref<Record<string, string>>({})

function pickField(f: SearchField): void {
  fieldName.value = f.name
  operator.value = f.operators[0] ?? null
  values.value = []
  entityQ.value = ''
  entityHits.value = []
  const keys = catalogueSources(f).map(s => s.key)
  if (keys.length) void catalogues.ensureLoaded(keys)
}

// ── 2. Condition ─────────────────────────────────────────────────────────────

const arity = computed(() => (field.value && operator.value ? valueArity(field.value.valueSource.kind, operator.value) : 'many'))

function pickOperator(op: string): void {
  if (op === operator.value) return
  operator.value = op
  // Dates and booleans change shape with the operator; lists keep their ticks.
  if (arity.value !== 'many') values.value = []
}

// ── 3. Values ────────────────────────────────────────────────────────────────

interface Option { value: SearchFilterValue, label: string }

function catalogueSources(f: SearchField): { key: CatalogueKey, type?: SearchEntityType }[] {
  const src = f.valueSource
  if (src.kind !== 'catalogue') return []
  if (src.catalogue) {
    const key = SEARCH_CATALOGUE_KEYS[src.catalogue]
    return key ? [{ key }] : []
  }
  return (src.catalogues ?? [])
    .filter(c => scope.value.includes(c.entityType) && SEARCH_CATALOGUE_KEYS[c.catalogue])
    .map(c => ({ key: SEARCH_CATALOGUE_KEYS[c.catalogue]!, type: c.entityType }))
}

/** Statuses of the scope's types; a name two types share is offered (and sent) per type. */
function statusOptions(f: SearchField): Option[] {
  const types = scope.value.filter(t => f.applicableTypes.includes(t))
  const lists = registry.statuses.filter(s => types.includes(s.entityType))
  const seen = new Map<string, number>()
  for (const l of lists) for (const s of l.statuses) seen.set(s.key, (seen.get(s.key) ?? 0) + 1)
  return lists.flatMap(l => l.statuses.map(s => seen.get(s.key)! > 1
    ? { value: `${l.entityType}:${s.key}`, label: `${s.displayName} (${searchEntityMeta(l.entityType).plural})` }
    : { value: s.key, label: s.displayName }))
}

const entityQ = ref('')
const entityHits = ref<Option[]>([])
let entityTimer: ReturnType<typeof setTimeout> | null = null
let entitySeq = 0

function onEntityInput(e: Event): void {
  entityQ.value = (e.target as HTMLInputElement).value
  if (entityTimer) clearTimeout(entityTimer)
  const type = field.value?.valueSource.entityType
  if (!type || !isQuickSearchable(entityQ.value)) {
    entityHits.value = []
    return
  }
  entityTimer = setTimeout(async () => {
    const mine = ++entitySeq
    try {
      const res = await useApi().get<QuickSearchResponse>(
        SEARCH_ROUTES.quick,
        { q: entityQ.value.trim(), perType: 10, types: type },
        { forbidden: 'soft', toast: false },
      )
      if (mine !== entitySeq) return
      entityHits.value = res.groups.flatMap(g => g.items).map(h => ({ value: h.entityId, label: h.code ? `${h.code} ${h.title}` : h.title }))
    }
    catch {
      if (mine === entitySeq) entityHits.value = []
    }
  }, 250)
}
onBeforeUnmount(() => {
  if (entityTimer) clearTimeout(entityTimer)
})

/** The tick list for list-valued kinds; null for booleans and dates. */
const options = computed<Option[] | null>(() => {
  const f = field.value
  if (!f) return null
  switch (f.valueSource.kind) {
    case 'status': return statusOptions(f)
    case 'enum': return (f.valueSource.values ?? []).map(v => ({ value: v.key, label: v.displayName }))
    case 'catalogue': {
      const sources = catalogueSources(f)
      return sources.flatMap(s => catalogues.options(s.key).map(i => ({
        value: i.id,
        label: s.type && sources.length > 1 ? `${i.name} (${searchEntityMeta(s.type).plural})` : i.name,
      })))
    }
    case 'user': {
      const me: Option[] = f.valueSource.allowsMe ? [{ value: 'me', label: 'Me' }] : []
      return [...me, ...(search.facets?.responsible ?? []).map(b => ({ value: b.id, label: b.name }))]
    }
    case 'entity': {
      // Keep what is already ticked visible while the reader searches for more.
      const kept = values.value.filter(v => !entityHits.value.some(h => h.value === v))
        .map(v => ({ value: v, label: picked.value[String(v)] ?? String(v) }))
      return [...kept, ...entityHits.value]
    }
    default: return null
  }
})

const isTicked = (v: SearchFilterValue) => values.value.includes(v)
function toggle(opt: Option, on: boolean): void {
  if (on && !isTicked(opt.value)) {
    if (values.value.length >= MAX_VALUES) return
    values.value = [...values.value, opt.value]
    picked.value = { ...picked.value, [String(opt.value)]: opt.label }
  }
  else if (!on) {
    values.value = values.value.filter(v => v !== opt.value)
  }
}

function setDay(i: number, e: Event): void {
  const next = [...values.value]
  next[i] = (e.target as HTMLInputElement).value
  values.value = next
}

// ── Add to ───────────────────────────────────────────────────────────────────

const target = ref<FilterTarget>(props.initialTarget)
const targetValue = computed({
  get: () => String(target.value),
  set: (v: string) => { target.value = v === 'main' || v === 'new' ? v : Number(v) },
})
const targets = computed(() => {
  const out = [{ value: 'main', label: `Main filters (${props.filter?.match ?? 'all'})` }]
  let n = 0
  props.filter?.conditions.forEach((c, i) => {
    if ('group' in c) out.push({ value: String(i), label: `Group ${++n} (${c.group.match})` })
  })
  out.push({ value: 'new', label: 'A new group' })
  return out
})

/** Does the condition land where every condition must hold, so a record without the field drops out? */
const narrows = computed(() => {
  const t = target.value
  if (t === 'new') return false
  if (t === 'main') return (props.filter?.match ?? 'all') === 'all'
  const c = props.filter?.conditions[t]
  return !!c && 'group' in c && c.group.match === 'all' && props.filter!.match === 'all'
})

const warning = computed(() => {
  const f = field.value
  if (!f || !narrows.value || appliesToScope(f)) return null
  const have = plurals(f.applicableTypes.filter(t => scope.value.includes(t))).map(s => s.toLowerCase())
  const list = have.length > 1 ? `${have.slice(0, -1).join(', ')} and ${have.at(-1)}` : have[0] ?? 'some records'
  return `Only ${list} have ${fieldLabel(f.name).toLowerCase()}. With “all filters”, the other records drop out of the results. To keep them, add this to a group.`
})

// ── Submit ───────────────────────────────────────────────────────────────────

const full = computed(() => countFieldConditions(props.filter) >= MAX_FIELD_CONDITIONS)

const complete = computed(() => {
  if (!field.value || !operator.value) return false
  const n = arity.value
  if (n === 0) return true
  if (n === 'many') return values.value.length > 0 && values.value.length <= MAX_VALUES
  return values.value.length === n && values.value.every(v => v !== '' && v != null)
})

function submit(): void {
  if (!complete.value || full.value || !field.value || !operator.value) return
  const condition = { field: field.value.name, operator: operator.value, values: arity.value === 0 ? [] : [...values.value] }
  const names: Record<string, string> = {}
  for (const v of condition.values) if (typeof v === 'string' && picked.value[v]) names[v] = picked.value[v]!
  emit('apply', addCondition(props.filter, target.value, condition), names)
}

const itemBase = 'flex w-full items-baseline gap-2 border-l-3 px-4 py-1.5 text-left text-body'
const itemOff = 'border-l-transparent text-surface-900 hover:bg-surface-100 dark:text-surface-100 dark:hover:bg-surface-700'
const itemOn = 'border-l-primary-600 bg-primary-50 font-semibold text-surface-900 dark:border-l-primary-400 dark:bg-primary-950/40 dark:text-surface-100'
const colHead = 'px-4 pb-2 text-2xs font-semibold uppercase tracking-widest text-surface-500 dark:text-surface-400'
const dayInput = 'border border-surface-300 bg-surface-0 px-2 py-1.5 text-body text-surface-900 dark:border-surface-700 dark:bg-surface-800 dark:text-surface-100'
</script>

<template>
  <div role="dialog" aria-label="Add a filter" class="flex max-h-[80dvh] w-[calc(100vw-2rem)] flex-col bg-surface-0 md:w-[46rem] dark:bg-surface-800">
    <div class="flex flex-wrap items-center gap-2.5 border-b-2 border-surface-900 px-4 py-3 dark:border-surface-100">
      <UIcon name="i-lucide-search" class="size-4 flex-none text-surface-500 dark:text-surface-400" />
      <input
        v-model="find"
        aria-label="Find a field"
        placeholder="Find a field…"
        class="min-w-0 flex-1 bg-transparent text-sm text-surface-900 outline-none placeholder:text-dimmed dark:text-surface-100"
      >
      <label for="add-filter-target" class="text-2xs font-semibold uppercase tracking-widest text-surface-500 dark:text-surface-400">Add to</label>
      <span class="relative inline-flex items-center">
        <select
          id="add-filter-target"
          v-model="targetValue"
          data-testid="add-filter-target"
          class="appearance-none border border-surface-300 bg-surface-0 py-1 pr-8 pl-2 text-body text-surface-900 dark:border-surface-700 dark:bg-surface-800 dark:text-surface-100"
        >
          <option v-for="t in targets" :key="t.value" :value="t.value">{{ t.label }}</option>
        </select>
        <UIcon name="i-lucide-chevron-down" class="pointer-events-none absolute right-2 size-4 text-surface-500 dark:text-surface-400" aria-hidden="true" />
      </span>
    </div>

    <p v-if="registry.failed" class="px-4 py-3 text-body text-surface-600 dark:text-surface-300">
      The filter fields could not be loaded.
      <button type="button" class="font-medium text-primary-700 underline dark:text-primary-300" @click="registry.ensureLoaded()">Try again</button>
    </p>

    <div class="grid min-h-0 flex-1 grid-cols-1 overflow-y-auto md:grid-cols-3 md:divide-x md:divide-surface-200 md:overflow-hidden dark:md:divide-surface-800">
      <!-- 1. Field -->
      <div data-testid="add-filter-fields" class="py-3 md:overflow-y-auto">
        <h4 :class="colHead">1. Field</h4>
        <div v-for="g in fieldGroups" :key="g.label" role="group" :aria-label="g.label">
          <div class="px-4 pt-2 pb-1 text-xs text-surface-500 dark:text-surface-400" aria-hidden="true">{{ g.label }}</div>
          <button
            v-for="f in g.fields"
            :key="f.name"
            type="button"
            :aria-pressed="fieldName === f.name"
            :class="[itemBase, fieldName === f.name ? itemOn : itemOff]"
            @click="pickField(f)"
          >
            <span>{{ fieldLabel(f.name) }}</span>
            <span v-if="g.label !== 'Every record type'" class="ml-auto truncate text-xs font-normal text-surface-500 dark:text-surface-400">{{ fieldHint(f) }}</span>
          </button>
        </div>
      </div>

      <!-- 2. Condition -->
      <div data-testid="add-filter-operators" class="border-t border-surface-200 py-3 md:overflow-y-auto md:border-t-0 dark:border-surface-800">
        <h4 :class="colHead">2. Condition</h4>
        <template v-if="field">
          <button
            v-for="op in field.operators"
            :key="op"
            type="button"
            :aria-pressed="operator === op"
            :class="[itemBase, operator === op ? itemOn : itemOff]"
            @click="pickOperator(op)"
          >
            {{ operatorLabel(op) }}
          </button>
        </template>
        <p v-else class="px-4 text-xs text-surface-500 dark:text-surface-400">Pick a field first.</p>
      </div>

      <!-- 3. Values -->
      <div data-testid="add-filter-values" class="border-t border-surface-200 py-3 md:overflow-y-auto md:border-t-0 dark:border-surface-800">
        <h4 :class="colHead">3. Values</h4>
        <template v-if="field && operator">
          <p v-if="arity === 0" class="px-4 text-xs text-surface-500 dark:text-surface-400">No value needed.</p>

          <div v-else-if="field.valueSource.kind === 'boolean'" role="radiogroup" :aria-label="fieldLabel(field.name)" class="flex flex-col">
            <label v-for="b in [true, false]" :key="String(b)" class="flex min-h-8 cursor-pointer items-center gap-2.5 px-4 text-body">
              <input type="radio" :name="`add-filter-${field.name}`" :checked="values[0] === b" class="accent-primary-700" @change="values = [b]">
              {{ b ? 'Yes' : 'No' }}
            </label>
          </div>

          <div v-else-if="field.valueSource.kind === 'date'" class="flex flex-col gap-2 px-4">
            <input type="date" :aria-label="arity === 2 ? 'From' : 'Day'" :value="values[0] ?? ''" :class="dayInput" @input="setDay(0, $event)">
            <template v-if="arity === 2">
              <span class="text-xs text-surface-500 dark:text-surface-400">and</span>
              <input type="date" aria-label="To" :value="values[1] ?? ''" :class="dayInput" @input="setDay(1, $event)">
            </template>
          </div>

          <template v-else>
            <div v-if="field.valueSource.kind === 'entity'" class="px-4 pb-2">
              <input
                :value="entityQ"
                :aria-label="`Find a ${fieldLabel(field.name).toLowerCase()}`"
                :placeholder="`Find a ${fieldLabel(field.name).toLowerCase()}…`"
                class="w-full border border-surface-300 bg-surface-0 px-2 py-1.5 text-body dark:border-surface-700 dark:bg-surface-800"
                @input="onEntityInput"
              >
            </div>
            <label
              v-for="opt in options ?? []"
              :key="String(opt.value)"
              class="flex min-h-8 items-center gap-2.5 px-4 text-body text-surface-900 dark:text-surface-100"
              :class="!isTicked(opt.value) && values.length >= MAX_VALUES ? 'opacity-50' : 'cursor-pointer'"
            >
              <input
                type="checkbox"
                class="size-4 flex-none accent-primary-700"
                :checked="isTicked(opt.value)"
                :disabled="!isTicked(opt.value) && values.length >= MAX_VALUES"
                @change="toggle(opt, ($event.target as HTMLInputElement).checked)"
              >
              <span class="min-w-0 flex-1 truncate">{{ opt.label }}</span>
            </label>
            <p v-if="values.length > 1" class="px-4 pt-2 text-xs text-surface-500 dark:text-surface-400">
              {{ operator === 'all' ? 'A record matches if it has every one.' : `${values.length} values picked: a record matches if it has any of them.` }}
            </p>
            <p v-if="values.length >= MAX_VALUES" class="px-4 pt-1 text-xs text-surface-500 dark:text-surface-400">50 values is the most one filter takes.</p>
          </template>
        </template>
      </div>
    </div>

    <div class="flex flex-wrap items-center gap-3 border-t border-surface-200 px-4 py-3 dark:border-surface-800" :class="warning ? 'bg-warning/10' : ''">
      <p v-if="warning" data-testid="add-filter-warning" role="note" class="min-w-0 flex-[1_1_18rem] text-body text-surface-800 dark:text-surface-200">
        <UIcon name="i-lucide-triangle-alert" class="mr-1 inline size-4 align-text-bottom text-warning" />{{ warning }}
      </p>
      <p v-if="full" class="min-w-0 flex-[1_1_18rem] text-body text-surface-600 dark:text-surface-300">
        You have 20 filters, the most a search takes. Remove one to add another.
      </p>
      <span v-else class="flex-1" />
      <UButton color="neutral" variant="outline" label="Cancel" @click="emit('cancel')" />
      <UButton data-testid="add-filter-submit" label="Add filter" :disabled="!complete || full" @click="submit" />
    </div>
  </div>
</template>
