<script setup lang="ts">
/**
 * AppPager — the page control with an optional rows-per-page selector.
 *
 * AppDataTable renders it under its tables, and the /notes and /interactions
 * lists render it under their feeds, so a full list page offers the same
 * sizes and the same control whether it is a table or not. Embedded panels
 * use AppPaginator instead, which has no size selector by design.
 *
 * Controlled: `page` is one-based (like the stores); the emitted `page` is
 * zero-based with the page size, PrimeVue's Paginator payload, because the
 * list handlers were written against it. A size change restarts at page 0.
 */
const props = defineProps<{
  /** One-based current page. */
  page: number
  rows: number
  totalRecords: number
  rowsPerPageOptions?: number[]
}>()

const emit = defineEmits<{ page: [{ page: number, rows: number }] }>()

function goToPage(next: number) {
  if (next === props.page) return
  emit('page', { page: next - 1, rows: props.rows })
}

function changePageSize(next: number) {
  if (next === props.rows) return
  emit('page', { page: 0, rows: next })
}
</script>

<template>
  <div
    data-test="app-data-table-pager"
    class="app-data-table__pager flex items-center justify-center gap-3"
  >
    <!-- The first/last («/») controls come from `showControls` (Reka UI's
         default: true) — `show-edges` is a separate concern, PAGE 1 and
         the LAST page always getting their own number (never swallowed
         into the surrounding ellipsis) once there are enough pages for
         reka-ui to need one at all. Kept on since PrimeVue's own paginator
         keeps both boundary pages visible the same way. -->
    <UPagination
      :page="page"
      :total="totalRecords"
      :items-per-page="rows"
      size="xs"
      show-edges
      color="neutral"
      variant="ghost"
      active-color="primary"
      active-variant="soft"
      @update:page="goToPage"
    />
    <span v-if="rowsPerPageOptions?.length" class="relative inline-flex items-center">
      <select
        data-test="app-data-table-rows"
        class="app-data-table__rows-select"
        :value="rows"
        aria-label="Rows per page"
        @change="changePageSize(Number(($event.target as HTMLSelectElement).value))"
      >
        <option v-for="n in rowsPerPageOptions" :key="n" :value="n">{{ n }}</option>
      </select>
      <UIcon name="i-lucide-chevron-down" class="pointer-events-none absolute right-2 size-3.5 text-surface-500 dark:text-surface-400" aria-hidden="true" />
    </span>
  </div>
</template>

<style>
/*
 * The look PrimeVue's paginator had (sadaqa's former paginator CSS, measured
 * against the Aura render). The table framing (background and dividers) is
 * AppDataTable's, since the list pages set their pager on a transparent
 * ground as PrimeVue's `!bg-transparent` pass-through did. UNSCOPED for the
 * same reason as AppDataTable's rules: a scoped `:global(.dark) .x` is dropped
 * at compile time.
 */
.app-data-table__pager {
  font-size: 0.75rem;
  padding: 0.375rem 0.5rem;
  color: var(--ui-text-muted);
}

/* Rows-per-page control — a native <select> standing in for PrimeVue's
 * p-select (28px tall; own chevron, inset from the edge), since a styled native element
 * needs no overlay/teleport plumbing for a single-purpose dropdown. */
.app-data-table__rows-select {
  appearance: none;
  width: 64px;
  height: 28px;
  border: 1px solid var(--color-surface-300);
  background: var(--ui-bg);
  padding: 0.25rem 1.75rem 0.25rem 0.5rem;
  font-size: 0.75rem;
  color: var(--color-surface-700);
}
:root.dark .app-data-table__rows-select {
  border-color: var(--color-surface-700);
  color: var(--color-surface-100);
}
</style>
