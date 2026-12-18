<script setup lang="ts">
/**
 * DocumentFilters — the advanced-filter popover for the documents list.
 *
 * The bar holds the search and the TYPE — type because "where is the MoU" is a
 * question this page exists to answer, unlike notes, where no type exists at
 * all. Everything else sits here: the record, the tags, who uploaded it, and
 * the created-date window.
 *
 * Binds straight to the list store's filter refs and live-applies on every
 * change; the page's active-filter state is the source of truth, so there is no
 * Apply button.
 */
import { useDocumentsListStore } from '~~/layers/documents/stores/useDocumentsListStore'

const store = useDocumentsListStore()
const cat = useCataloguesStore()
const { toIsoDate } = useAppFormatters()

onMounted(() => cat.ensureLoaded(['tag']))

const open = ref(false)

// The directory offers active tags only; a selected tag retired since keeps its name from the rows on screen.
const tagItems = computed(() =>
  cat.optionsForFilter('tag', store.tagIds, store.items.flatMap((row) => row.tags)),
)

// Count of the groups set here — drives the trigger's badge. The bar's type is
// excluded: it is visible, so badging it would count twice.
const activeCount = computed(() => {
  let n = 0
  if (store.owner) n++
  if (store.tagIds.length) n++
  if (store.uploadedByUserId) n++
  if (store.createdFrom) n++
  if (store.createdTo) n++
  return n
})

// `UserPicker` holds `string | undefined`; the store holds `string | null`.
const uploaderId = computed<string | undefined>({
  get: () => store.uploadedByUserId ?? undefined,
  set: (id) => { store.uploadedByUserId = id ?? null },
})

/**
 * Date-window bridge: AppDatePicker holds a Date, the store holds date strings.
 *
 * `toIsoDate`, NOT `toISOString()`. The endpoint takes a DATE and rejects a
 * timestamp — but the trap is the naive fix: `toISOString()` reports the UTC
 * day, and for a caller east of UTC local midnight falls on the day BEFORE, so
 * every filter silently shifts back one and still returns 200.
 *
 * ⚠ A SKEW REMAINS AND CANNOT BE CLOSED. This sends the day the caller clicked,
 * which is right — but the endpoint matches a whole UTC day. At UTC+3, the
 * caller's 29 July runs 28T21:00Z–29T21:00Z while the server matches
 * 29T00:00Z–29T23:59Z: three hours dropped at the start, three unexpected hours
 * added at the end. The parameter is a date, not an instant, so "my local day"
 * is not expressible. Sending the UTC day of local midnight would be worse — it
 * would shift the label the caller picked.
 */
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
  store.owner = null
  store.tagIds = []
  store.uploadedByUserId = null
  store.createdFrom = null
  store.createdTo = null
  store.applyFilters()
}
</script>

<template>
  <UPopover v-model:open="open">
    <UButton
      color="neutral"
      variant="outline"
      icon="i-lucide-sliders-horizontal"
    >
      Filters
      <UBadge v-if="activeCount" data-test="document-filters-count" :label="String(activeCount)" size="sm" color="error" class="size-4 min-w-0 justify-center p-0" />
    </UButton>

    <template #content>
      <div class="flex w-80 flex-col gap-4">
        <!-- The record: two steps, one kind, so one owner array (`DocumentOwnerFilter`). -->
        <div data-test="document-filters-record" class="flex flex-col gap-1">
          <span class="text-xs font-medium text-surface-600 dark:text-surface-400">Attached to</span>
          <DocumentOwnerFilter v-model="store.owner" class="[&>*]:w-full" @change="apply" />
        </div>

        <!-- Tags: AND, like every tag filter. -->
        <div data-test="document-filters-tags" class="flex flex-col gap-1">
          <span class="text-xs font-medium text-surface-600 dark:text-surface-400">Tags</span>
          <USelectMenu
            v-model="store.tagIds"
            :items="tagItems"
            label-key="name"
            value-key="id"
            multiple
            placeholder="Any tag"
            size="sm"
            class="w-full"
            @update:model-value="apply"
          >
            <template #default="{ modelValue, ui }">
              <AppMultiSelectValue :model-value="modelValue" :items="tagItems" :max-labels="2" placeholder="Any tag" :ui="ui" />
            </template>
          </USelectMenu>
        </div>

        <div class="flex flex-col gap-1">
          <UserPicker v-model:user-id="uploaderId" label="Uploaded by" @update:user-id="apply" />
        </div>

        <!-- Created window: from / to, each independently optional and INCLUSIVE,
             so the same date in both is a usable one-day query. -->
        <div class="flex flex-col gap-3 border border-surface-200 p-3 dark:border-surface-700">
          <p class="flex items-center gap-1.5 text-2xs font-semibold uppercase tracking-widest text-surface-400">
            <UIcon name="i-lucide-calendar" class="text-[10px]" />
            Uploaded between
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
            data-test="document-filters-clear"
            icon="i-lucide-funnel-x"
            :disabled="!activeCount"
            @click="clearAdvanced"
          />
        </div>
      </div>
    </template>
  </UPopover>
</template>
