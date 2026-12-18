<script setup lang="ts">
/**
 * ContactFilters — the Filters popover for the contacts list.
 *
 * Holds what the bar does not: country, language and tags. The bar keeps the
 * search and Status. A DRAFT, applied at once (`useContactFilterDraft`):
 * opening copies the store, Apply writes it back with one fetch, Cancel or a
 * click away throws it out.
 */
import { useContactFilterDraft } from '~~/layers/contacts/composables/useContactFilterDraft'

const cat = useCataloguesStore()

onMounted(() => cat.ensureLoaded(['country', 'language', 'tag']))

const open = ref(false)

// Status lives in the bar on a desktop, so the popover leaves it alone.
const { draft, seed, clear, apply: applyDraft, activeCount } = useContactFilterDraft({ withStatus: false })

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
      <UBadge v-if="activeCount" :label="String(activeCount)" size="sm" class="size-4 min-w-0 justify-center p-0" />
    </UButton>

    <template #content>
      <div class="flex w-96 flex-col">
        <div class="flex items-center justify-between border-b border-surface-200 px-4 py-3 dark:border-surface-700">
          <p class="text-sm font-semibold text-surface-900 dark:text-surface-50">Filters</p>
          <UButton color="neutral" variant="link" size="xs" label="Clear all" @click="clear" />
        </div>

        <div class="flex max-h-[60vh] flex-col gap-4 overflow-y-auto px-4 py-4">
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
            <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Language</label>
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
        </div>

        <div class="flex justify-end gap-2 border-t border-surface-200 px-4 py-3 dark:border-surface-700">
          <UButton color="neutral" variant="ghost" label="Cancel" @click="open = false" />
          <UButton label="Apply" @click="apply" />
        </div>
      </div>
    </template>
  </UPopover>
</template>
