<script setup lang="ts">
/**
 * CampaignFilters — the Filters popover for the campaigns list.
 *
 * Holds what the bar does not: Type, the run window, Tags and Include
 * archived. The bar keeps the search and Status. A DRAFT, applied at once
 * (`useCampaignFilterDraft`): opening copies the store, Apply writes it back
 * with one fetch, Cancel or a click away throws it out.
 */
import { useCampaignFilterDraft } from '~~/layers/campaigns/composables/useCampaignFilterDraft'

const cat = useCataloguesStore()

onMounted(() => cat.ensureLoaded(['campaignType', 'tag']))

const open = ref(false)

// Status lives in the bar on a desktop, so the popover leaves it alone.
const {
  draft, seed, clear, apply: applyDraft, activeCount, fromDate, toDate,
} = useCampaignFilterDraft({ withStatus: false })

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
        data-test="campaign-filters-count"
        :label="String(activeCount)"
        size="sm"
        class="size-4 min-w-0 justify-center p-0"
      />
    </UButton>

    <template #content>
      <div class="flex w-96 flex-col">
        <div class="flex items-center justify-between border-b border-surface-200 px-4 py-3 dark:border-surface-700">
          <p class="text-sm font-semibold text-surface-900 dark:text-surface-50">Filters</p>
          <UButton color="neutral" variant="link" size="xs" label="Clear all" @click="clear" />
        </div>

        <div class="flex max-h-[60vh] flex-col gap-4 overflow-y-auto px-4 py-4">
          <div class="flex flex-col gap-1.5">
            <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Type</label>
            <USelectMenu
              v-model="draft.campaignTypeIds"
              :items="cat.options('campaignType')"
              label-key="name"
              value-key="id"
              multiple
              placeholder="Any type"
              size="sm"
            />
          </div>

          <div class="flex flex-col gap-1.5">
            <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">Running between</span>
            <div class="grid grid-cols-2 gap-2">
              <AppDatePicker v-model="fromDate" placeholder="From" size="sm" show-button-bar />
              <AppDatePicker v-model="toDate" placeholder="To" size="sm" show-button-bar />
            </div>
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

          <label class="flex items-center gap-3 border-t border-surface-200 pt-4 dark:border-surface-700">
            <span class="flex flex-col">
              <span class="text-sm font-medium text-surface-900 dark:text-surface-50">Include archived</span>
              <span class="text-xs text-surface-500 dark:text-surface-400">Archived campaigns are hidden by default</span>
            </span>
            <USwitch v-model="draft.includeArchived" class="ml-auto" />
          </label>
        </div>

        <div class="flex justify-end gap-2 border-t border-surface-200 px-4 py-3 dark:border-surface-700">
          <UButton color="neutral" variant="ghost" label="Cancel" @click="open = false" />
          <UButton data-test="campaign-filters-apply" label="Apply" @click="apply" />
        </div>
      </div>
    </template>
  </UPopover>
</template>
