<script setup lang="ts">
/**
 * NoteFilters — the advanced-filter popover for the global notes feed.
 *
 * Holds the axes that refine a set you already have: the author, and the
 * created-date window. The body search and the owner filter stay in the
 * always-visible row, because they are what someone opens `/notes` to ask —
 * what was written lately, or what exists on this record. `TaskFilters` draws
 * the line in the same place for the same reason.
 *
 * Binds straight to the list store's filter refs and live-applies on every
 * change; the active-filter state on the page is the source of truth, so there
 * is no Apply button.
 */
import { useNotesListStore } from '~~/layers/notes/stores/useNotesListStore'

const store = useNotesListStore()
const { toIsoDate } = useAppFormatters()

// Count of advanced groups with a value — drives the trigger's badge. The core
// row's filters are deliberately excluded: they are visible, so badging them
// would count the same filter twice.
const activeCount = computed(() => {
  let n = 0
  if (store.authorUserId) n++
  if (store.createdFrom) n++
  if (store.createdTo) n++
  return n
})

// `UserPicker` holds `string | undefined`; the store holds `string | null`.
const authorId = computed<string | undefined>({
  get: () => store.authorUserId ?? undefined,
  set: (id) => { store.authorUserId = id ?? null },
})

// Date-window bridge: AppDatePicker holds a Date, the store holds date strings.
// `toIsoDate`, NOT `toISOString()`. The endpoint takes a DATE and rejects a
// timestamp with a 400 — but the trap is the naive fix, not the old code:
// `toISOString()` reports the UTC day, and for a caller east of UTC local
// midnight falls on the day BEFORE. This app formats en-AU and its callers sit
// at UTC+3, so that conversion would shift every filter back a day, return 200,
// and show the wrong rows. `toIsoDate` reads the local parts and never converts.
const createdFromDate = computed<Date | null>({
  get: () => (store.createdFrom ? new Date(store.createdFrom) : null),
  set: (d) => { store.createdFrom = d ? toIsoDate(d) : null },
})
const createdToDate = computed<Date | null>({
  get: () => (store.createdTo ? new Date(store.createdTo) : null),
  set: (d) => { store.createdTo = d ? toIsoDate(d) : null },
})

function apply() {
  store.applyFilters()
}

function clearAdvanced() {
  store.authorUserId = null
  store.createdFrom = null
  store.createdTo = null
  store.applyFilters()
}
</script>

<template>
  <UPopover>
    <UButton
      color="neutral"
      variant="outline"
      icon="i-lucide-sliders-horizontal"
    >
      Filters
      <UBadge v-if="activeCount" :label="String(activeCount)" size="sm" color="error" class="size-4 min-w-0 justify-center p-0" />
    </UButton>

    <template #content>
      <div class="flex w-80 flex-col gap-4">
        <div class="flex flex-col gap-1">
          <UserPicker v-model:user-id="authorId" label="Author" @update:user-id="apply" />
        </div>

        <!-- Created window: from / to, each independently optional and INCLUSIVE,
             so the same date in both is a usable one-day query. -->
        <div class="flex flex-col gap-3 border border-surface-200 p-3 dark:border-surface-700">
          <p class="flex items-center gap-1.5 text-2xs font-semibold uppercase tracking-widest text-surface-400">
            <UIcon name="i-lucide-calendar" class="text-[10px]" />
            Written between
          </p>

          <div class="flex flex-col gap-1">
            <label class="text-xs font-medium text-surface-600 dark:text-surface-400">From</label>
            <AppDatePicker
              v-model="createdFromDate"
              placeholder="Any date"
              size="sm"
              show-button-bar
              @update:model-value="apply"
            />
          </div>

          <div class="flex flex-col gap-1">
            <label class="text-xs font-medium text-surface-600 dark:text-surface-400">To</label>
            <AppDatePicker
              v-model="createdToDate"
              placeholder="Any date"
              size="sm"
              show-button-bar
              @update:model-value="apply"
            />
          </div>
        </div>

        <div class="flex justify-end">
          <UButton
            color="neutral"
            variant="ghost"
            label="Clear"
            icon="i-lucide-funnel-x"
            :disabled="!activeCount"
            @click="clearAdvanced"
          />
        </div>
      </div>
    </template>
  </UPopover>
</template>
