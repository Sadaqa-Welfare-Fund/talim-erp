<script setup lang="ts">
/**
 * SearchPalette — the ⌘K quick search: a query, a "look only in" type limiter,
 * the top hits per type from `GET /api/srm/search/quick`, matching tags, and a
 * way on to the full `/search` page.
 *
 * A HAND-ROLLED LISTBOX, NOT UCommandPalette. The palette's results come from
 * the server per keystroke and its keys mean more than "select": ⇧↵ leaves for
 * the search page, Tab limits the type. The input is a combobox driving one
 * flat list of options through `aria-activedescendant`, so focus never leaves
 * the field and every option is reachable from the keyboard.
 *
 * ON A PHONE (<md) the same component goes full-screen (MobileQuick): a back
 * button, type chips carrying their counts (one type at a time, or All), and a
 * "See all N results and filter" call to action at the bottom.
 *
 * Out of scope here: recent and saved searches, recently opened records.
 */
import type { CatalogueItem } from '~~/layers/shared/types/catalogue'
import { SEARCH_ENTITY_TYPES, type SearchEntityType, type SearchHit } from '../types/search'
import { SEARCH_ENTITY_META, searchEntityMeta } from '../constants/search-entities'
import { searchHitLink } from '../utils/search-links'
import { foldedIncludesAll, highlightSegments } from '../utils/highlight'
import { searchPageLocation, tagFilter } from '../utils/search-url'
import { QUICK_MAX_LENGTH, useQuickSearchStore } from '../stores/useQuickSearchStore'

/** Tag suggestions shown at most. */
const MAX_TAGS = 5

const open = defineModel<boolean>('open', { default: false })

const store = useQuickSearchStore()
const catalogues = useCataloguesStore()
const { canRead } = useSrmAccess()
const phone = useMediaQuery('(max-width: 767.98px)')

const uid = useId()
const listboxId = `${uid}-listbox`
const input = ref<HTMLInputElement | null>(null)

/** The types this reader may open, in the canonical order. Only these are offered as chips. */
const readableTypes = computed<SearchEntityType[]>(() =>
  SEARCH_ENTITY_TYPES.filter(t => canRead(SEARCH_ENTITY_META[t].resource!)),
)
const canReadTags = computed(() => canRead('catalogues'))

watch(open, (isOpen) => {
  if (isOpen) {
    if (canReadTags.value) void catalogues.ensureLoaded(['tag'])
  }
  else {
    store.reset()
  }
}, { immediate: true })

// ── Types ────────────────────────────────────────────────────────────────────

const selected = computed(() => store.types)
const isSelected = (t: SearchEntityType) => selected.value.includes(t)

/**
 * A type's hit count for the chips. The backend honours the limiter, so a
 * limited reply knows nothing of the other types: the counts come from the
 * last unlimited reply for this query, else from the reply itself.
 */
function countOf(t: SearchEntityType): number {
  return store.counts?.[t] ?? store.result?.groups.find(g => g.entityType === t)?.count ?? 0
}

/** "All N": the unlimited total, or the reply's own when it was not limited. */
const allCount = computed<number | undefined>(() =>
  store.allTotal ?? (store.result && selected.value.length === 0 ? store.result.total : undefined),
)

/** Desktop: each chip toggles its type in or out of the limiter. */
function toggleType(t: SearchEntityType): void {
  const next = isSelected(t) ? selected.value.filter(x => x !== t) : [...selected.value, t]
  store.setTypes(readableTypes.value.filter(x => next.includes(x)))
}

/** Phone: one type at a time; picking the current one again (or All) clears it. */
function pickType(t: SearchEntityType | null): void {
  store.setTypes(t && !(selected.value.length === 1 && selected.value[0] === t) ? [t] : [])
}

/** Tab: none → first readable type → the next → … → none. */
function cycleType(): void {
  const types = readableTypes.value
  const at = types.indexOf(selected.value[0] as SearchEntityType)
  const next = types[at + 1]
  store.setTypes(next ? [next] : [])
}

/** A chip's words: on a phone, with the type's hit count once there is an answer. */
function chipLabel(t: SearchEntityType): string {
  const plural = SEARCH_ENTITY_META[t].plural
  return phone.value && store.result ? `${plural} ${countOf(t)}` : plural
}

/** On a phone the chips are the types that answered (plus the chosen one); before any answer, every readable type. */
const chipTypes = computed<SearchEntityType[]>(() =>
  phone.value && store.result
    ? readableTypes.value.filter(t => countOf(t) > 0 || isSelected(t))
    : readableTypes.value,
)

// ── Options ──────────────────────────────────────────────────────────────────

type PaletteOption =
  | { kind: 'hit', key: string, hit: SearchHit }
  | { kind: 'tag', key: string, tag: CatalogueItem }
  | { kind: 'page', key: string }

interface PaletteSection {
  key: string
  label: string
  count?: number
  dot?: string
  options: PaletteOption[]
}

/** The answer's groups, kept to the limiter (the server applies it too; this is belt and braces). */
const groups = computed(() => {
  const res = store.result
  if (!store.searchable || !res) return []
  return res.groups.filter(g => g.items.length > 0 && (selected.value.length === 0 || isSelected(g.entityType)))
})

const shownTotal = computed(() => groups.value.reduce((sum, g) => sum + g.count, 0))

const tagOptions = computed<CatalogueItem[]>(() => {
  if (!store.searchable || !canReadTags.value) return []
  return catalogues.options('tag').filter(t => foldedIncludesAll(t.name, store.q)).slice(0, MAX_TAGS)
})

const sections = computed<PaletteSection[]>(() => {
  const out: PaletteSection[] = groups.value.map((g) => {
    const meta = searchEntityMeta(g.entityType)
    return {
      key: g.entityType,
      label: meta.plural,
      count: g.count,
      dot: meta.dot,
      options: g.items.map(hit => ({ kind: 'hit' as const, key: `hit-${hit.entityType}-${hit.entityId}`, hit })),
    }
  })
  if (tagOptions.value.length) {
    out.push({ key: 'tags', label: 'Tags', options: tagOptions.value.map(tag => ({ kind: 'tag' as const, key: `tag-${tag.id}`, tag })) })
  }
  out.push({ key: 'actions', label: store.searchable ? 'Actions' : 'Go to', options: [{ kind: 'page', key: 'page' }] })
  return out
})

const flat = computed(() => sections.value.flatMap(s => s.options))
const indexOf = (opt: PaletteOption) => flat.value.indexOf(opt)
const optionId = (i: number) => `${uid}-option-${i}`

const active = ref(0)
watch(flat, () => {
  active.value = 0
})
watch(active, (i) => {
  if (import.meta.client) document.getElementById(optionId(i))?.scrollIntoView?.({ block: 'nearest' })
})

// ── Actions ──────────────────────────────────────────────────────────────────

function close(): void {
  open.value = false
}

function openSearchPage(): void {
  void navigateTo(searchPageLocation({ q: store.q, types: selected.value }))
  close()
}

function activate(opt: PaletteOption | undefined): void {
  if (!opt) return
  if (opt.kind === 'hit') void navigateTo(searchHitLink(opt.hit))
  else if (opt.kind === 'tag') void navigateTo(searchPageLocation({ filter: tagFilter(opt.tag.id) }))
  else return openSearchPage()
  close()
}

/** The hits on screen answer an older query (a newer one is debouncing or in flight). */
const stale = computed(() => store.loading || store.resultQ !== store.q.trim())

function onKeydown(e: KeyboardEvent): void {
  // Enter that confirms an IME composition is not a choice.
  if (e.isComposing || e.keyCode === 229) return
  const n = flat.value.length
  if (e.key === 'ArrowDown') {
    e.preventDefault()
    active.value = (active.value + 1) % n
  }
  else if (e.key === 'ArrowUp') {
    e.preventDefault()
    active.value = (active.value - 1 + n) % n
  }
  else if (e.key === 'Enter') {
    e.preventDefault()
    const opt = flat.value[active.value]
    // A hit of the previous answer is not what the reader typed for: take the query to the search page.
    if (e.shiftKey || (opt?.kind === 'hit' && stale.value)) openSearchPage()
    else activate(opt)
  }
  else if (e.key === 'Tab' && !e.shiftKey && readableTypes.value.length) {
    e.preventDefault()
    cycleType()
  }
}

function onInput(e: Event): void {
  store.setQuery((e.target as HTMLInputElement).value)
}

function clearQuery(): void {
  store.setQuery('')
  input.value?.focus()
}

/** Reka focuses the first tabbable on open; the field is where typing starts. */
function focusInput(e: Event): void {
  e.preventDefault()
  input.value?.focus()
}

// ── Row text ─────────────────────────────────────────────────────────────────

const marks = (text: string) => highlightSegments(text, store.q)

function hitMeta(hit: SearchHit): string {
  const parent = hit.parent?.name ? `On ${hit.parent.name}` : null
  if (phone.value) return [hit.statusDisplayName, parent].filter(Boolean).join(', ')
  return hit.statusDisplayName ?? parent ?? ''
}

const pageLabel = computed(() => store.searchable ? `Open “${store.q.trim()}” in search page` : 'Search page with filters')

/** "Tasks", "Projects or Notes", "Partners, Projects or Notes"; "records" without a limiter. */
const limitedNoun = computed(() => {
  const names = selected.value.map(t => SEARCH_ENTITY_META[t].plural)
  if (names.length === 0) return 'records'
  return names.length === 1 ? names[0]! : `${names.slice(0, -1).join(', ')} or ${names.at(-1)}`
})

/** The visible status line: only what the list itself cannot say. */
const statusText = computed(() => {
  if (!store.searchable) return null
  if (store.failed) return 'Search failed. Check your connection and try again.'
  if (!store.result) return store.loading ? 'Searching…' : null
  return groups.value.length === 0 && !store.loading ? `No ${limitedNoun.value} match “${store.q.trim()}”.` : null
})

/** What the always-present live region announces: the status, else the result count. */
const announcement = computed(() => {
  if (statusText.value) return statusText.value
  if (!store.searchable || !store.result || store.loading) return ''
  return shownTotal.value === 1 ? '1 result' : `${shownTotal.value} results`
})

const chipBase = 'inline-flex flex-none items-center gap-1.5 border font-medium transition-colors'
const chipSize = computed(() => phone.value ? 'h-9 px-3 text-body' : 'px-2 py-1 text-xs')
const chipOff = 'border-surface-300 text-surface-700 hover:border-surface-500 dark:border-surface-700 dark:text-surface-300'
const chipOn = 'border-primary-600 bg-primary-50 text-primary-800 dark:border-primary-400 dark:bg-primary-950/40 dark:text-primary-200'
</script>

<template>
  <UModal
    v-model:open="open"
    title="Search everything"
    :fullscreen="phone"
    :class="phone ? '' : 'max-w-[45rem] top-24 translate-y-0'"
    :content="{ onOpenAutoFocus: focusInput }"
  >
    <template #content>
      <div class="flex min-h-0 flex-1 flex-col" :class="phone ? 'h-full' : 'max-h-[calc(100dvh-8rem)]'">
        <!-- The field -->
        <div class="flex flex-none items-center gap-2.5 border-b-2 border-surface-900 px-4 py-3 dark:border-surface-100" :class="phone ? 'pl-1' : ''">
          <UButton
            v-if="phone"
            icon="i-lucide-chevron-left"
            variant="ghost"
            color="neutral"
            class="size-11 justify-center"
            aria-label="Close search"
            @click="close"
          />
          <UIcon name="i-lucide-search" class="size-5 flex-none text-surface-500 dark:text-surface-400" />
          <input
            ref="input"
            :value="store.q"
            type="text"
            role="combobox"
            aria-label="Search"
            aria-autocomplete="list"
            aria-expanded="true"
            :aria-controls="listboxId"
            :aria-activedescendant="flat.length ? optionId(active) : undefined"
            :maxlength="QUICK_MAX_LENGTH"
            autocomplete="off"
            spellcheck="false"
            placeholder="Search partners, projects, contacts, notes…"
            class="min-w-0 flex-1 bg-transparent text-lead font-medium text-surface-900 outline-none placeholder:text-dimmed dark:text-surface-100"
            @input="onInput"
            @keydown="onKeydown"
          >
          <UButton
            v-if="phone && store.q"
            icon="i-lucide-x"
            variant="ghost"
            color="neutral"
            class="size-11 justify-center"
            aria-label="Clear"
            @click="clearQuery"
          />
          <UKbd v-if="!phone" value="esc" />
        </div>

        <!-- Look only in -->
        <div
          v-if="readableTypes.length"
          class="flex flex-none items-center gap-1.5 px-4"
          :class="phone ? 'overflow-x-auto border-b-2 border-surface-900 py-3 dark:border-surface-100' : 'flex-wrap pt-3 pb-1'"
        >
          <span v-if="!phone" class="mr-1 text-xs text-surface-500 dark:text-surface-400">Look only in</span>
          <button
            v-if="phone"
            type="button"
            :aria-pressed="selected.length === 0"
            :class="[chipBase, chipSize, selected.length === 0 ? chipOn : chipOff]"
            @click="pickType(null)"
          >
            <span class="tabular-nums">{{ allCount !== undefined ? `All ${allCount}` : 'All' }}</span>
          </button>
          <button
            v-for="t in chipTypes"
            :key="t"
            type="button"
            :aria-pressed="isSelected(t)"
            :class="[chipBase, chipSize, isSelected(t) ? chipOn : chipOff]"
            @click="phone ? pickType(t) : toggleType(t)"
          >
            <span class="size-2.5 flex-none" :class="SEARCH_ENTITY_META[t].dot" />
            <span class="tabular-nums">{{ chipLabel(t) }}</span>
          </button>
        </div>

        <p v-if="statusText" class="flex-none px-4 pt-3 text-body text-surface-500 dark:text-surface-400">
          {{ statusText }}
        </p>
        <!-- Always in the page, so its first message is announced too. -->
        <p role="status" class="sr-only">{{ announcement }}</p>

        <!-- Options -->
        <div :id="listboxId" role="listbox" aria-label="Results" class="min-h-0 flex-1 overflow-y-auto pb-2">
          <div v-for="section in sections" :key="section.key" role="group" :aria-label="section.label">
            <div class="flex items-center gap-2 px-4 pt-3 pb-1" aria-hidden="true">
              <span v-if="section.dot" class="size-2.5 flex-none" :class="section.dot" />
              <span class="text-2xs font-semibold uppercase tracking-widest text-surface-500 dark:text-surface-400">{{ section.label }}</span>
              <span v-if="section.count !== undefined" class="text-xs tabular-nums text-surface-500 dark:text-surface-400">{{ section.count }}</span>
            </div>

            <div
              v-for="opt in section.options"
              :id="optionId(indexOf(opt))"
              :key="opt.key"
              role="option"
              :aria-selected="indexOf(opt) === active"
              :aria-keyshortcuts="opt.kind === 'page' && !phone ? 'Shift+Enter' : undefined"
              class="flex cursor-pointer items-center gap-3 border-l-3 px-4 py-2 text-sm text-surface-900 dark:text-surface-100"
              :class="indexOf(opt) === active
                ? 'border-l-primary-600 bg-primary-50 dark:border-l-primary-400 dark:bg-primary-950/40'
                : 'border-l-transparent'"
              @mousemove="active = indexOf(opt)"
              @mousedown.prevent
              @click="activate(opt)"
            >
              <div v-if="opt.kind === 'hit'" class="min-w-0 flex-1">
                <div :class="phone ? '' : 'flex items-baseline gap-2'">
                  <div class="truncate" :class="phone ? '' : 'min-w-0 flex-1'">
                    <b v-if="opt.hit.code" class="mr-2 font-semibold">{{ opt.hit.code }}</b>
                    <template v-for="(seg, i) in marks(opt.hit.title)" :key="i">
                      <mark v-if="seg.match" class="bg-primary-100 text-inherit dark:bg-primary-900/60">{{ seg.text }}</mark>
                      <template v-else>{{ seg.text }}</template>
                    </template>
                  </div>
                  <div
                    v-if="hitMeta(opt.hit)"
                    class="truncate text-xs text-surface-500 dark:text-surface-400"
                    :class="phone ? 'mt-0.5' : 'ml-auto max-w-[40%] flex-none'"
                  >
                    {{ hitMeta(opt.hit) }}
                  </div>
                </div>
                <!-- Notes and documents: the matching passage, on its own line. -->
                <div v-if="opt.hit.excerpt" class="mt-0.5 truncate text-xs text-surface-600 dark:text-surface-400">
                  <template v-for="(seg, i) in marks(opt.hit.excerpt)" :key="i">
                    <mark v-if="seg.match" class="bg-primary-100 text-inherit dark:bg-primary-900/60">{{ seg.text }}</mark>
                    <template v-else>{{ seg.text }}</template>
                  </template>
                </div>
              </div>

              <template v-else-if="opt.kind === 'tag'">
                <UIcon name="i-lucide-tag" class="size-4 flex-none text-surface-500 dark:text-surface-400" />
                <span class="min-w-0 flex-1 truncate">
                  <template v-for="(seg, i) in marks(opt.tag.name)" :key="i">
                    <mark v-if="seg.match" class="bg-primary-100 text-inherit dark:bg-primary-900/60">{{ seg.text }}</mark>
                    <template v-else>{{ seg.text }}</template>
                  </template>
                </span>
                <span class="flex-none text-xs text-surface-500 dark:text-surface-400">Tag</span>
              </template>

              <template v-else>
                <UIcon name="i-lucide-list-filter" class="size-4 flex-none text-surface-500 dark:text-surface-400" />
                <span class="min-w-0 flex-1 truncate">{{ pageLabel }}</span>
                <span v-if="!phone" class="flex flex-none items-center gap-0.5" aria-hidden="true"><UKbd value="shift" /><UKbd value="enter" /></span>
              </template>
            </div>
          </div>
        </div>

        <!-- Desktop: key hints. Phone: the way on to the full results. -->
        <div
          v-if="!phone"
          class="flex flex-none flex-wrap items-center gap-4 border-t border-surface-200 px-4 py-2.5 text-xs text-surface-500 dark:border-surface-800 dark:text-surface-400"
        >
          <span class="flex items-center gap-1"><UKbd value="arrowup" /><UKbd value="arrowdown" /> Move</span>
          <span class="flex items-center gap-1"><UKbd value="enter" /> Open</span>
          <span class="flex items-center gap-1"><UKbd value="tab" /> Look only in a record type</span>
        </div>
        <div
          v-else-if="store.searchable && store.result"
          class="flex-none border-t border-surface-200 bg-surface-50 px-4 pt-3 pb-5 dark:border-surface-800 dark:bg-surface-900"
        >
          <UButton block size="lg" class="h-12 justify-center" @click="openSearchPage">
            See all {{ shownTotal }} results and filter
          </UButton>
        </div>
      </div>
    </template>
  </UModal>
</template>
