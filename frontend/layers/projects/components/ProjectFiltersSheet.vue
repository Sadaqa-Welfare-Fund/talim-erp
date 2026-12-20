<script setup lang="ts">
/**
 * ProjectFiltersSheet — the projects list's filters on a phone.
 *
 * The phone bar holds the search and this square button, labelled with how
 * many filters are set. It opens a bottom sheet with EVERY filter, Status
 * included — all seven, the closed ones too (on a desktop the working statuses
 * sit in the bar and the closed ones in the popover; here the bar has no room).
 *
 * Status and Priority are chips to tap; tapping the picked priority again
 * clears it. Country, Type and Tags are rows naming the current value; a row
 * opens its field full screen (`PartnerFilterPicker`). The run window is a
 * From/To pair in place.
 *
 * Same DRAFT as the desktop popover (`useProjectFilterDraft`): picks stay in
 * the sheet until Show projects applies them with one fetch; closing the sheet
 * any other way throws them out. Clear all empties the sheet; the search is
 * left alone.
 */
import PartnerFilterPicker from '~~/layers/partners/components/PartnerFilterPicker.vue'
import {
  ALL_STATUS_OPTIONS,
  PRIORITY_OPTIONS,
  useProjectFilterDraft,
} from '~~/layers/projects/composables/useProjectFilterDraft'

const cat = useCataloguesStore()

onMounted(() => cat.ensureLoaded(['country', 'projectType', 'tag']))

const open = ref(false)
const {
  draft, seed, clear, apply: applyDraft, activeCount, statusChoice, fromDate, toDate,
} = useProjectFilterDraft({ withStatus: true })

watch(open, (isOpen) => {
  if (isOpen) seed()
})

async function apply() {
  open.value = false
  await applyDraft()
}

function togglePriority(value: string) {
  draft.priority = draft.priority === value ? null : value
}

// ── Long fields: a row each, opening a full-screen picker ───────────────────
type FieldKey = 'countryIds' | 'projectTypeIds' | 'tagIds'
interface Option { id: string, name: string }
interface Field {
  key: FieldKey
  title: string
  items: () => Option[]
}

const fields: Field[] = [
  { key: 'countryIds', title: 'Country', items: () => cat.options('country') as Option[] },
  { key: 'projectTypeIds', title: 'Type', items: () => cat.options('projectType') as Option[] },
  // Retired tags still picked need a labelled option to be released.
  { key: 'tagIds', title: 'Tags', items: () => cat.optionsForFilter('tag', draft.tagIds, []) as Option[] },
]

function summary(f: Field): string {
  const ids = draft[f.key]
  if (!ids.length) return 'Any'
  const items = f.items()
  return ids.map((id) => items.find((o) => o.id === id)?.name ?? id).join(', ')
}

const activeField = ref<Field | null>(null)
const pickerOpen = computed({
  get: () => activeField.value != null,
  set: (isOpen) => { if (!isOpen) activeField.value = null },
})
const pickerValue = computed({
  get: () => (activeField.value ? draft[activeField.value.key] : []) as string[],
  set: (value) => {
    if (activeField.value) draft[activeField.value.key] = (value ?? []) as string[]
  },
})
</script>

<template>
  <USlideover v-model:open="open" side="bottom" title="Filters" :ui="{ content: 'max-h-[90dvh]' }">
    <button
      type="button"
      data-test="project-filters-phone-trigger"
      :aria-label="activeCount ? `Filters, ${activeCount} active` : 'Filters'"
      aria-haspopup="dialog"
      class="relative flex w-10 shrink-0 self-stretch items-center justify-center border"
      :class="activeCount
        ? 'border-surface-900 bg-surface-900 text-surface-0 dark:border-surface-0 dark:bg-surface-0 dark:text-surface-900'
        : 'border-surface-300 bg-surface-0 text-surface-900 dark:border-surface-600 dark:bg-surface-800 dark:text-surface-50'"
      @click="open = true"
    >
      <UIcon name="i-lucide-sliders-horizontal" class="size-5" aria-hidden="true" />
      <span
        v-if="activeCount"
        data-test="project-filters-phone-count"
        class="absolute right-1 top-0.5 text-2xs font-semibold tabular-nums"
        aria-hidden="true"
      >{{ activeCount }}</span>
    </button>

    <template #body>
      <div class="flex flex-col gap-5">
        <div data-test="sheet-status" class="flex flex-col gap-2">
          <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">Status</span>
          <div class="grid grid-cols-3 gap-2">
            <UButton
              v-for="o in ALL_STATUS_OPTIONS"
              :key="o.value"
              :label="o.label"
              :aria-pressed="String(statusChoice === o.value)"
              :color="statusChoice === o.value ? 'primary' : 'neutral'"
              :variant="statusChoice === o.value ? 'solid' : 'outline'"
              size="lg"
              block
              @click="statusChoice = o.value"
            />
          </div>
        </div>

        <div data-test="sheet-priority" class="flex flex-col gap-2">
          <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">Priority</span>
          <div class="grid grid-cols-4 gap-2">
            <UButton
              v-for="o in PRIORITY_OPTIONS"
              :key="o.value"
              :label="o.label"
              :aria-pressed="String(draft.priority === o.value)"
              :color="draft.priority === o.value ? 'primary' : 'neutral'"
              :variant="draft.priority === o.value ? 'solid' : 'outline'"
              size="lg"
              block
              @click="togglePriority(o.value)"
            />
          </div>
        </div>

        <div data-test="sheet-window" class="flex flex-col gap-2">
          <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">Running between</span>
          <div class="grid grid-cols-2 gap-2">
            <AppDatePicker v-model="fromDate" placeholder="Any start" show-button-bar />
            <AppDatePicker v-model="toDate" placeholder="Any end" show-button-bar />
          </div>
        </div>

        <div class="flex flex-col">
          <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">More</span>
          <button
            v-for="f in fields"
            :key="f.key"
            type="button"
            data-test="sheet-row"
            class="flex min-h-13 w-full items-center gap-3 border-b border-surface-200 text-left dark:border-surface-700"
            @click="activeField = f"
          >
            <span class="text-[15px] font-medium text-surface-900 dark:text-surface-50">{{ f.title }}</span>
            <span class="ml-auto max-w-40 truncate text-sm text-surface-500 dark:text-surface-400">{{ summary(f) }}</span>
            <UIcon name="i-lucide-chevron-right" class="size-4.5 shrink-0 text-surface-400" aria-hidden="true" />
          </button>
        </div>
      </div>

      <PartnerFilterPicker
        v-model:open="pickerOpen"
        v-model="pickerValue"
        :title="activeField?.title ?? ''"
        :items="activeField?.items() ?? []"
        multiple
        searchable
      />
    </template>

    <template #footer>
      <div class="flex w-full gap-2">
        <UButton
          data-test="sheet-clear"
          color="neutral"
          variant="outline"
          size="lg"
          label="Clear all"
          class="justify-center"
          @click="clear"
        />
        <UButton data-test="sheet-apply" block size="lg" label="Show projects" class="flex-1" @click="apply" />
      </div>
    </template>
  </USlideover>
</template>
