<script setup lang="ts">
/**
 * /interactions — every recorded action across the workspace, newest first.
 *
 * THE ONE SURFACE THAT MIXES EVERY MODULE. The five per-record audit trails
 * answer "what happened to THIS partner"; this answers "what happened lately",
 * which nothing could ask before. That difference is what drives the two
 * decisions this page makes differently from its neighbours: the entries group
 * by day, and the marker's colour reports the module rather than the act's tone.
 *
 * NO SEARCH BOX, and its absence is deliberate rather than pending. The endpoint
 * has no text search, so `AppFilterBar` — which always renders one — is not used
 * here and the row is composed directly. A box that filtered the loaded page
 * would narrow twenty rows of three hundred while looking like it narrowed all
 * of them.
 *
 * NO STATISTICS STRIP, for the same kind of reason. `/notes` has one because a
 * statistics endpoint exists; there is none here, and a strip computed from the
 * current page would describe the page while looking like it described the feed.
 *
 * GATED BY AN AUDITING RIGHT. `srm:interactions.read` is granted by no resource
 * permission and grants none — so the page can legitimately show that a partner
 * was edited to a reader who cannot open that partner, which is why the entries
 * link conditionally.
 */
import AppFailedState from '~~/layers/shared/components/AppFailedState.vue'
import { useInteractionFeedStore } from '~~/layers/interactions/stores/useInteractionFeedStore'
import { SRM_INTERACTIONS_READ } from '~~/layers/shared/constants/srm-permissions'

definePageMeta({
  title: 'Interaction History',
  subtitle: 'Every recorded action across the workspace, newest first',
  layout: 'dashboard',
  /**
   * The tile hides the page; this refuses it. Both are needed: hiding a link is
   * not access control, and a caller reaching the URL directly must be sent away
   * rather than shown an empty stream they would read as "nothing happened".
   *
   * Not `srmReadGuard`, which is built around the read/manage pair this
   * permission deliberately has no manage half of.
   */
  middleware: () => {
    const { hasPermission } = useMyAccess()
    if (!hasPermission(SRM_INTERACTIONS_READ)) return navigateTo('/')
  },
})

const store = useInteractionFeedStore()

/**
 * A phone gets the shape the other lists take: the module chips scroll in the
 * bar beside one Filters button (`InteractionFiltersSheet`), and the pager gives
 * way to Load more, which appends.
 */
const phone = useMediaQuery('(max-width: 767.98px)')

/**
 * The sizes `/notes` offers, minus its five: an entry here is one dense line
 * rather than prose, so a five-row feed would be mostly chrome.
 */
const rowsPerPageOptions = [10, 20, 50]

// The catalogue is guarded inside the store, so a revisit costs nothing.
onMounted(() => {
  // A page number left by the desktop pager would start the phone list in the
  // middle.
  if (phone.value) store.pageNumber = 1
  store.fetchActionCatalogue()
  store.fetch()
})

function onPage(e: { page: number, rows: number }) {
  // The paginator is zero-based; the API is one-based.
  store.setPage({ pageNumber: e.page + 1, pageSize: e.rows })
}

/** The actor filter holds `string | undefined`; the store holds `string | null`. */
const actorId = computed<string | undefined>({
  get: () => store.actorUserId ?? undefined,
  set: (id) => {
    store.actorUserId = id ?? null
    store.applyFilters()
  },
})
</script>

<template>
  <AppCard>
    <!-- Composed rather than `AppFilterBar`: see the note above on the search box. -->
    <div
      data-testid="interactions-filter-bar"
      class="flex items-center gap-2 border-b border-surface-100 py-3 dark:border-surface-700"
      :class="phone ? 'pl-4' : 'flex-wrap px-4'"
    >
      <template v-if="phone">
        <!-- The chips scroll sideways; the Filters button stays put at the edge. -->
        <div class="min-w-0 flex-1 overflow-x-auto [scrollbar-width:none]">
          <InteractionModuleChips v-model="store.entityTypes" @change="store.applyFilters()" />
        </div>
        <div class="shrink-0 pr-4">
          <InteractionFiltersSheet />
        </div>
      </template>

      <template v-else>
        <InteractionModuleChips v-model="store.entityTypes" @change="store.applyFilters()" />

        <!-- `label="Person"`, not the component's "Manager" default: here the user
             being picked is whoever acted, not somebody being assigned.

             `hide-label`, because this is a filter row rather than a form: the
             picker's stacked label would make it taller than the chips beside
             it. The label survives as the control's accessible name. -->
        <UserPicker v-model:user-id="actorId" label="Person" hide-label class="w-52" />

        <div class="ml-auto flex items-center gap-2">
          <InteractionFilters />
          <UButton
            v-if="store.hasActiveFilters"
            icon="i-lucide-funnel-x"
            color="neutral"
            variant="outline"
            square
            aria-label="Clear All Filters"
            @click="store.resetFilters()"
          />
        </div>
      </template>
    </div>

    <div v-if="store.loading && !store.items.length" class="flex justify-center py-16">
      <UIcon name="i-lucide-loader-circle" class="text-2xl text-surface-400 animate-spin" />
    </div>

    <!-- A failed read leaves no entries; checked before the empty statements
         so it is never printed as "no activity". -->
    <AppFailedState
      class="mx-4 my-3"
      v-else-if="store.error && !store.items.length"
      title="Activity could not be loaded"
      :retrying="store.loading"
      @retry="store.fetch()"
    />

    <!-- Two empty states, because they are two situations. Nothing recorded has
         no action to offer: activity is not something a reader creates here. -->
    <AppEmptyState
      class="mx-4 my-3"
      v-else-if="!store.items.length && !store.hasActiveFilters"
      icon="i-lucide-history"
      title="No activity recorded yet"
      subtitle="Actions taken across partners, contacts, campaigns, projects and tasks appear here."
    />

    <AppEmptyState
      class="mx-4 my-3"
      v-else-if="!store.items.length"
      icon="i-lucide-funnel-x"
      title="No activity matches these filters"
      subtitle="Try a wider date range, another module, or a different person."
    >
      <template #action>
        <UButton variant="outline" label="Clear Filters" icon="i-lucide-funnel-x" @click="store.resetFilters()" />
      </template>
    </AppEmptyState>

    <div v-else :class="{ 'opacity-60 transition-opacity': store.loading }">
      <InteractionFeed :entries="store.items" />

      <!-- A phone appends with Load more; its count says what is on screen. -->
      <div v-if="phone" class="flex flex-col items-stretch gap-2.5 px-4 pb-4 pt-3">
        <UButton
          v-if="store.hasMore"
          data-testid="interactions-load-more"
          color="neutral"
          variant="outline"
          size="lg"
          block
          :loading="store.loadingMore"
          :label="`Load ${store.pageSize} more`"
          @click="store.loadMore()"
        />
        <span data-testid="interactions-phone-count" class="text-center text-xs tabular-nums text-surface-500 dark:text-surface-400">Showing {{ store.items.length }} of {{ store.reachableCount }} actions</span>
      </div>

      <!-- `AppPager` rather than `AppPaginator`, following `/notes`:
           `AppPaginator` deliberately offers no page-size selector because it
           exists for embedded panels, whose size is fixed. A full list page
           offers the sizes, the same pager the table pages get from
           `AppDataTable`.

           `reachableCount`, NOT the raw total: the endpoint refuses past a depth
           ceiling, and a control offering page twelve would turn a designed
           limit into a toast. -->
      <div v-else class="px-4 pb-2">
        <AppPager
          v-if="store.reachableCount > store.pageSize"
          :page="store.pageNumber"
          :rows="store.pageSize"
          :total-records="store.reachableCount"
          :rows-per-page-options="rowsPerPageOptions"
          @page="onPage"
        />
      </div>

      <p
        v-if="store.truncatedByDepth"
        class="border-t border-surface-100 px-4 py-3 text-2xs text-surface-400 dark:border-surface-700"
      >
        Showing the most recent {{ store.reachableCount }} of {{ store.totalCount }} actions.
        Narrow the date range, the module or the person to reach older activity.
      </p>
    </div>
  </AppCard>
</template>
