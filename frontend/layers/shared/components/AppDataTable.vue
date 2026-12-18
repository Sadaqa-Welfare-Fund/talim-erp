<script setup lang="ts" generic="T extends object">
/**
 * AppDataTable — the table primitive, on Nuxt UI's UTable (TanStack Table).
 *
 * PrimeVue's DataTable took paging behaviour as props; UTable has none built in.
 * This adapter speaks the vocabulary sadaqa's tables already pass (value, lazy,
 * paginator, rows, totalRecords, rowsPerPageOptions, dataKey, rowClass, @page
 * with PrimeVue's payload), so a table built for PrimeVue moved over as a rename
 * plus a `columns` array (one entry per former column) and `#<key>-cell` slots.
 *
 * No sorting: no talim table sorts today — the endpoints fix the order.
 *
 * `variant` replaces the per-table `:pt` objects the PrimeVue tables carried —
 * it only changes the table's OWN wrapper framing (border); header and
 * row backgrounds stay the normal opaque `ui.table` colours in every variant,
 * matching PrimeVue (see the `--bare` rule below for why):
 *   card  — hairline border, square (the default DataTable look)
 *   flush — no border (index pages, whose AppCard already frames it)
 *   bare  — no border, clipped (panels embedded in a detail page
 *           whose own card is the frame)
 */
export interface AppDataTableColumn {
  key: string
  header?: string
  class?: string
  style?: string
}

export interface AppDataTablePageEvent {
  first: number
  rows: number
  page: number
  pageCount: number
}

const props = withDefaults(
  defineProps<{
    value?: T[]
    columns?: AppDataTableColumn[]
    loading?: boolean
    /** Server owns paging: `value` is already the current page. */
    lazy?: boolean
    paginator?: boolean
    rows?: number
    totalRecords?: number
    rowsPerPageOptions?: number[]
    dataKey?: string
    rowClass?: (row: T) => string | undefined
    /** Hover highlight + pointer + `row-click`. */
    rowHover?: boolean
    variant?: 'card' | 'flush' | 'bare'
  }>(),
  {
    value: () => [],
    columns: () => [],
    loading: false,
    lazy: false,
    paginator: false,
    rows: 10,
    totalRecords: undefined,
    rowsPerPageOptions: undefined,
    dataKey: undefined,
    rowClass: undefined,
    rowHover: false,
    variant: 'card',
  },
)

const emit = defineEmits<{
  'page': [event: AppDataTablePageEvent]
  'row-click': [event: { data: T, originalEvent: Event }]
}>()

const slots = useSlots()

// ── Paging ─────────────────────────────────────────────────────────────
const pageSize = ref(props.rows)
watch(() => props.rows, (r) => { pageSize.value = r })

const total = computed(() => props.totalRecords ?? props.value.length)
const pageCount = computed(() => Math.max(1, Math.ceil(total.value / pageSize.value)))
const page = ref(1)

// A new data set that no longer reaches the current page (a filter change on
// a lazy table, or the server reporting a smaller `totalRecords`) puts the
// pager back on a page that exists — and, like PrimeVue's own Paginator,
// EMITS that move, not just applies it silently: a lazy caller's `value` is
// still the old (now out-of-range) page's rows until it refetches, and only
// the `page` event tells it to.
watch(pageCount, (n) => {
  if (page.value > n) {
    page.value = n
    emit('page', { first: (n - 1) * pageSize.value, rows: pageSize.value, page: n - 1, pageCount: n })
  }
})

const displayRows = computed(() => {
  if (props.lazy || !props.paginator) return props.value
  const start = (page.value - 1) * pageSize.value
  return props.value.slice(start, start + pageSize.value)
})

function goToPage(next: number) {
  if (next === page.value) return
  page.value = next
  emit('page', { first: (next - 1) * pageSize.value, rows: pageSize.value, page: next - 1, pageCount: pageCount.value })
}

function changePageSize(next: number) {
  if (next === pageSize.value) return
  pageSize.value = next
  page.value = 1
  emit('page', { first: 0, rows: next, page: 0, pageCount: Math.max(1, Math.ceil(total.value / next)) })
}

// AppPager speaks `{ page (zero-based), rows }`; a new `rows` is a size change.
function onPagerPage(e: { page: number, rows: number }) {
  if (e.rows !== pageSize.value) changePageSize(e.rows)
  else goToPage(e.page + 1)
}

// ── UTable wiring ──────────────────────────────────────────────────────
const tableColumns = computed(() =>
  props.columns.map((col) => ({
    id: col.key,
    accessorKey: col.key,
    header: col.header ?? '',
    meta: { class: { th: col.class, td: col.class }, style: { th: col.style, td: col.style } },
  })),
)

const tableMeta = computed(() => ({
  class: {
    tr: (row: { original: T }) =>
      [props.rowClass?.(row.original), props.rowHover ? 'cursor-pointer' : undefined].filter(Boolean).join(' '),
  },
}))

// A `computed`, not a one-time conditional at setup: a caller that swaps
// `dataKey` (or hands it down reactively from a prop of its own) needs
// UTable's row-identity function to follow, not freeze at mount.
const getRowId = computed(() => (
  props.dataKey
    ? (row: T) => String((row as Record<string, unknown>)[props.dataKey!])
    : undefined
))

function onSelect(e: Event, row: { original: T }) {
  if (props.rowHover) emit('row-click', { data: row.original, originalEvent: e })
}

// UTable gives a selectable row role="button" and tabindex="0" but no key
// handler, so Enter/Space on a focused row are handled here (delegated from
// the wrapper) with the same payload as a click. Only keys pressed on the row
// itself count — a button or input inside a cell keeps its own keys. Rows map
// by position: this table never sorts, so DOM order is `displayRows` order.
function onRowKeydown(e: KeyboardEvent) {
  if (!props.rowHover || (e.key !== 'Enter' && e.key !== ' ')) return
  const tr = e.target as HTMLElement
  if (tr.tagName !== 'TR' || tr.getAttribute('role') !== 'button') return
  const trs = [...(tr.parentElement?.querySelectorAll(':scope > tr[role="button"]') ?? [])]
  const data = displayRows.value[trs.indexOf(tr)]
  if (data === undefined) return
  e.preventDefault()
  emit('row-click', { data, originalEvent: e })
}

/** UTable hands cell slots a TanStack cell context (`{ row, ... }` with a
 * TanStack Row); callers get the plain object back, as PrimeVue's `data`
 * slot prop was, so migrating a `#body` template needs no reshaping. */
// eslint-disable-next-line @typescript-eslint/no-explicit-any
function unwrap(p: any): any {
  const row = p?.row as { original?: unknown } | undefined
  return row && 'original' in row ? { ...p, row: row.original } : p
}

const forwarded = computed(() => Object.keys(slots))
</script>

<template>
  <div class="app-data-table" :class="`app-data-table--${variant}`" @keydown="onRowKeydown">
    <UTable
      :data="displayRows"
      :columns="tableColumns"
      :loading="loading"
      :get-row-id="getRowId"
      :meta="tableMeta as never"
      :on-select="rowHover ? onSelect : undefined"
      class="w-full"
    >
      <template v-for="name in forwarded" :key="name" #[name]="p">
        <slot :name="name" v-bind="unwrap(p)" />
      </template>
    </UTable>

    <AppPager
      v-if="paginator"
      :page="page"
      :rows="pageSize"
      :total-records="total"
      :rows-per-page-options="rowsPerPageOptions"
      @page="onPagerPage"
    />
  </div>
</template>

<style>
/*
 * The look the PrimeVue DataTables had (sadaqa's former DataTable and
 * paginator CSS, measured against the Aura render), per variant.
 * The shared cell typography (header/body colour, padding, dividers) lives
 * in app.config.ts's `ui.table` slots, since it applies to every variant;
 * only the container framing differs here.
 *
 * UNSCOPED on purpose, like sadaqa's former DataTable CSS was: a scoped
 * `<style>`'s `:global(.dark) .foo` (ancestor global class + scoped
 * descendant, needed because `.dark` sits on `<html>`, outside this
 * component) does not survive Vue's scoped-CSS compilation — the rule is
 * silently dropped, not just unmatched — so every dark-mode override below
 * would render as the light value. The class names are BEM-specific enough
 * (`app-data-table__…`) to carry no collision risk unscoped.
 *
 * Colours use ledger-ui.css's `--ui-*` tokens, which already flip with
 * `.dark`, so no `:root.dark` clause is needed here.
 */
.app-data-table--card {
  border: 1px solid var(--ui-border);
  overflow: hidden;
}

/* bare: still clipped (it sits inside its own detail-page
 * panel) but has no border of its own — the wrapper div itself stays
 * transparent so it never paints a visible edge, but the header/body rows
 * INSIDE it are the normal opaque `ui.table` colours (surface-0/800): the
 * measured PrimeVue render paints those on every variant, flush and bare
 * included — its own `bare` `:pt` only strips border/padding, and does not
 * actually make th/tr transparent (its `!bg-transparent` targets slots
 * PrimeVue itself never uses for those backgrounds). Matching that means NOT
 * special-casing thead/tr backgrounds per variant here. */
.app-data-table--bare {
  overflow: hidden;
  background: transparent;
}

/* The pager's own look lives in AppPager.vue; under a table it also takes
 * the table's ground and dividers. */
.app-data-table > .app-data-table__pager {
  background: var(--ui-bg);
  border-top: 1px solid var(--ui-border-muted);
  /* PrimeVue wrapped its paginator in a bottom `<nav>` that carried a SECOND,
   * separate 1px border of its own — not the paginator div's top divider
   * (that's the `border-top` above) — a plain closing edge in the stronger `--ui-border` colour (not
   * `--ui-border-muted`). Without it the whole component renders exactly
   * 1px shorter than PrimeVue's, even though every row and the paginator's
   * own content already line up pixel-for-pixel. */
  border-bottom: 1px solid var(--ui-border);
}
</style>
