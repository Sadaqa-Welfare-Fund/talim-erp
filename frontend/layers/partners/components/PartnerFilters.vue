<script setup lang="ts">
/**
 * PartnerFilters — the Filters popover for the partners list.
 *
 * Holds everything the bar does not: risk, partner type, MoU, the six catalogue
 * multi-selects and the order. The bar keeps only the search and Status.
 *
 * A DRAFT, APPLIED AT ONCE (`usePartnerFilterDraft`): opening copies the store,
 * Apply writes it back with one fetch, Cancel or a click away throws it out.
 *
 * The catalogue filters are AND (intersection) on the backend; the group
 * eyebrow states that once. Partner type is OR and sits outside that group, so
 * the two are never read as one rule.
 *
 * ORDER IS HERE BUT IS NOT A FILTER: it narrows nothing, so it adds nothing to
 * the badge and stays out of `hasActiveFilters`.
 */
import { PARTNER_SORT_OPTIONS } from '~~/layers/partners/constants/partner-sort'
import { MOU_OPTIONS as mouOptions, usePartnerFilterDraft } from '~~/layers/partners/composables/usePartnerFilterDraft'

const cat = useCataloguesStore()

onMounted(() => cat.ensureLoaded(['riskLevel', 'partnerType', 'country', 'language', 'programArea', 'redFlag', 'tag']))

const open = ref(false)

// Status lives in the bar on a desktop, so the popover leaves it alone.
const { draft, seed, clear: clearDraft, apply: applyDraft, activeCount, mouChoice } = usePartnerFilterDraft({ withStatus: false })

// The directory offers active tags only. A selected tag retired since still needs a labelled option to be
// deselected; a partner list row carries no tags to name it from, so it gets the generic retired label.
const tagFilterItems = computed(() => cat.optionsForFilter('tag', draft.tagIds, []))

watch(open, (isOpen) => {
  if (isOpen) seed()
})

function cancel() {
  open.value = false
}

async function apply() {
  open.value = false
  await applyDraft()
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
      <UBadge v-if="activeCount" :label="String(activeCount)" size="sm" class="size-4 min-w-0 justify-center p-0" />
    </UButton>

    <template #content>
      <div class="flex w-96 flex-col">
        <div class="flex items-center justify-between border-b border-surface-200 px-4 py-3 dark:border-surface-700">
          <p class="text-sm font-semibold text-surface-900 dark:text-surface-50">Filters</p>
          <UButton
            color="neutral"
            variant="link"
            size="xs"
            label="Clear all"
            @click="clearDraft"
          />
        </div>

        <div class="flex max-h-[60vh] flex-col gap-4 overflow-y-auto px-4 py-4">
          <div class="flex flex-col gap-1.5">
            <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Risk</label>
            <AppSelectButton
              v-model="draft.riskLevel"
              :options="cat.options('riskLevel')"
              option-label="name"
              option-value="id"
              aria-label="Risk"
            />
          </div>

          <div class="flex flex-col gap-1.5">
            <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Partner type</label>
            <USelectMenu
              v-model="draft.partnerTypeId"
              :items="cat.options('partnerType')"
              label-key="name"
              value-key="id"
              placeholder="Any type"
              size="sm"
              clear
            />
          </div>

          <div class="flex flex-col gap-1.5">
            <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">MoU signed</label>
            <AppSelectButton
              v-model="mouChoice"
              :options="mouOptions"
              option-label="label"
              option-value="value"
              :allow-empty="false"
              aria-label="MoU signed"
            />
          </div>

          <!-- The catalogue filters. All AND — the eyebrow says it once. -->
          <div class="flex flex-col gap-3 border border-surface-200 p-3 dark:border-surface-700">
            <p class="flex items-center gap-1.5 text-2xs font-semibold uppercase tracking-widest text-surface-400">
              <UIcon name="i-lucide-funnel" class="text-[10px]" />
              Catalogues: matches <span class="text-primary-600 dark:text-primary-400">all</span>
            </p>

            <div class="flex flex-col gap-1">
              <label class="text-xs font-medium text-surface-600 dark:text-surface-400">Countries</label>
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

            <div class="flex flex-col gap-1">
              <label class="text-xs font-medium text-surface-600 dark:text-surface-400">Languages</label>
              <USelectMenu
                v-model="draft.languageIds"
                :items="cat.options('language')"
                label-key="name"
                value-key="id"
                multiple
                placeholder="Any language"
                size="sm"
              />
            </div>

            <div class="flex flex-col gap-1">
              <label class="text-xs font-medium text-surface-600 dark:text-surface-400">Served areas</label>
              <USelectMenu
                v-model="draft.servedProgramAreaIds"
                :items="cat.options('programArea')"
                label-key="name"
                value-key="id"
                multiple
                placeholder="Any area"
                size="sm"
                :search-input="false"
              />
            </div>

            <div class="flex flex-col gap-1">
              <label class="text-xs font-medium text-surface-600 dark:text-surface-400">Judged areas</label>
              <USelectMenu
                v-model="draft.judgedProgramAreaIds"
                :items="cat.options('programArea')"
                label-key="name"
                value-key="id"
                multiple
                placeholder="Any area"
                size="sm"
                :search-input="false"
              />
            </div>

            <div class="flex flex-col gap-1">
              <label class="text-xs font-medium text-surface-600 dark:text-surface-400">Red flags</label>
              <USelectMenu
                v-model="draft.redFlagIds"
                :items="cat.options('redFlag')"
                label-key="name"
                value-key="id"
                multiple
                placeholder="Any flag"
                size="sm"
                :search-input="false"
              />
            </div>

            <!-- Searchable, unlike its neighbours — the tag catalogue is the one
                 that grows without bound. -->
            <div class="flex flex-col gap-1">
              <label class="text-xs font-medium text-surface-600 dark:text-surface-400">Tags</label>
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
          </div>

          <div class="flex flex-col gap-1.5">
            <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Order by</label>
            <USelectMenu
              v-model="draft.sort"
              :items="PARTNER_SORT_OPTIONS"
              label-key="label"
              value-key="value"
              placeholder="Default order"
              size="sm"
              clear
              :search-input="false"
            />
          </div>
        </div>

        <div class="flex justify-end gap-2 border-t border-surface-200 px-4 py-3 dark:border-surface-700">
          <UButton color="neutral" variant="ghost" label="Cancel" @click="cancel" />
          <UButton label="Apply" @click="apply" />
        </div>
      </div>
    </template>
  </UPopover>
</template>
