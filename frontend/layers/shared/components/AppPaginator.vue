<script setup lang="ts">
/**
 * AppPaginator — the one paging control every partner detail panel uses.
 *
 * Exists so the panels are identical BY CONSTRUCTION rather than by three sets
 * of props happening to agree. Before this, the tables drove PrimeVue's built-in
 * DataTable paginator while the audit timeline drove a standalone one, and they
 * drifted: the tables offered a rows-per-page dropdown and the timeline did not.
 *
 * There is deliberately no `rowsPerPageOptions`. The page size is fixed by the
 * panel and not the user's decision to make — offering the choice adds a control
 * whose only effect is letting someone make the panel taller than it should be.
 * A panel that needs a different size passes `rows`; it cannot offer a selector.
 * Full list pages that do offer sizes use AppPager.
 *
 * Renders nothing when everything fits on one page, so a short list carries no
 * controls at all.
 *
 * Renders Nuxt UI's UPagination. Usage — the table panels place this beneath
 * their AppDataTable, which is what keeps them matching the timeline:
 *
 *   <AppPaginator :rows="5" :total-records="store.totalCount"
 *                 :page-number="store.query.pageNumber" @page="store.setPage($event)" />
 */
interface Props {
  /** Fixed page size. Not user-changeable by design. */
  rows: number
  totalRecords: number
  /** One-based, as the API reports it. */
  pageNumber: number
}

const props = defineProps<Props>()

const emit = defineEmits<{ page: [{ page: number, rows: number }] }>()

const visible = computed(() => props.totalRecords > props.rows)

// UPagination is one-based like the store; the emitted `page` stays zero-based
// because every panel's handler was written against PrimeVue's payload.
function onPage(p: number) {
  emit('page', { page: p - 1, rows: props.rows })
}
</script>

<template>
  <div v-if="visible" class="flex justify-center pt-2">
    <UPagination
      :page="pageNumber"
      :total="totalRecords"
      :items-per-page="rows"
      size="xs"
      show-edges
      color="neutral"
      variant="ghost"
      active-color="primary"
      active-variant="soft"
      @update:page="onPage"
    />
  </div>
</template>
