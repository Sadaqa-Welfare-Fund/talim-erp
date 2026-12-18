<script setup lang="ts">
/**
 * ProjectFilters — the Filters popover for the projects list.
 *
 * Holds what the bar does not: Priority, Country, Type, the run window, Tags,
 * and the two closed statuses ("Closed without delivery"). The bar keeps the
 * search and the working statuses. A DRAFT, applied at once
 * (`useProjectFilterDraft`): opening copies the store, Apply writes it back
 * with one fetch, Cancel or a click away throws it out.
 */
import {
  CLOSED_STATUS_OPTIONS,
  PRIORITY_OPTIONS,
  useProjectFilterDraft,
} from '~~/layers/projects/composables/useProjectFilterDraft'

const cat = useCataloguesStore()

onMounted(() => cat.ensureLoaded(['projectType', 'country', 'tag']))

const open = ref(false)

// The working statuses live in the bar; only a closed pick moves status here.
const {
  draft, seed, clear, apply: applyDraft, activeCount, closedStatus, fromDate, toDate,
} = useProjectFilterDraft({ withStatus: false })

/** Any is `null`: no priority param. */
const priorityOptions = [{ label: 'Any', value: null }, ...PRIORITY_OPTIONS]

// The directory offers active tags only. List rows carry no tags, so a selected tag retired since reads as 'Unknown'.
const tagFilterItems = computed(() => cat.optionsForFilter('tag', draft.tagIds, []))

watch(open, (isOpen) => {
  if (isOpen) seed()
})

async function apply() {
  open.value = false
  await applyDraft()
}
</script>

<template>
  <UPopover v-model:open="open">
    <UButton color="neutral" variant="outline" icon="i-lucide-sliders-horizontal">
      Filters
      <UBadge
        v-if="activeCount"
        data-test="project-filters-count"
        :label="String(activeCount)"
        size="sm"
        class="size-4 min-w-0 justify-center p-0"
      />
    </UButton>

    <template #content>
      <div class="flex w-[26rem] flex-col">
        <div class="flex items-center justify-between border-b border-surface-200 px-4 py-3 dark:border-surface-700">
          <p class="text-sm font-semibold text-surface-900 dark:text-surface-50">Filters</p>
          <UButton color="neutral" variant="link" size="xs" label="Clear all" @click="clear" />
        </div>

        <div class="flex max-h-[60vh] flex-col gap-4 overflow-y-auto px-4 py-4">
          <div class="flex flex-col gap-1.5">
            <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">Priority</span>
            <AppSelectButton
              v-model="draft.priority"
              :options="priorityOptions"
              option-label="label"
              option-value="value"
              :allow-empty="false"
              aria-label="Priority"
              class="w-full [&>button]:flex-1"
            />
          </div>

          <!-- Country — AND (intersection) on the backend. -->
          <div class="flex flex-col gap-1.5">
            <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Country</label>
            <USelectMenu
              v-model="draft.countryIds"
              :items="cat.options('country')"
              :filter-fields="['name', 'code']"
              label-key="name"
              value-key="id"
              multiple
              placeholder="Any country"
              size="sm"
            />
          </div>

          <div class="flex flex-col gap-1.5">
            <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Type</label>
            <USelectMenu
              v-model="draft.projectTypeIds"
              :items="cat.options('projectType')"
              label-key="name"
              value-key="id"
              multiple
              placeholder="Any type"
              size="sm"
            />
          </div>

          <!-- Period OVERLAP, not a creation range. -->
          <div class="flex flex-col gap-1.5">
            <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">Running between</span>
            <div class="grid grid-cols-2 gap-2">
              <AppDatePicker v-model="fromDate" placeholder="Any start" size="sm" show-button-bar />
              <AppDatePicker v-model="toDate" placeholder="Any end" size="sm" show-button-bar />
            </div>
            <span class="text-xs text-surface-500 dark:text-surface-400">Projects running at any point between these dates.</span>
          </div>

          <div class="flex flex-col gap-1.5">
            <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Tags</label>
            <USelectMenu
              v-model="draft.tagIds"
              :items="tagFilterItems"
              label-key="name"
              value-key="id"
              multiple
              placeholder="Any tag"
              size="sm"
            />
          </div>

          <div class="flex flex-col gap-1.5 border-t border-surface-200 pt-4 dark:border-surface-700">
            <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">Closed without delivery</span>
            <AppSelectButton
              v-model="closedStatus"
              :options="CLOSED_STATUS_OPTIONS"
              option-label="label"
              option-value="value"
              aria-label="Closed statuses"
              class="w-full [&>button]:flex-1"
            />
            <span class="text-xs text-surface-500 dark:text-surface-400">Picking one replaces the status chosen in the bar.</span>
          </div>
        </div>

        <div class="flex justify-end gap-2 border-t border-surface-200 px-4 py-3 dark:border-surface-700">
          <UButton color="neutral" variant="ghost" label="Cancel" @click="open = false" />
          <UButton data-test="project-filters-apply" label="Apply" @click="apply" />
        </div>
      </div>
    </template>
  </UPopover>
</template>
