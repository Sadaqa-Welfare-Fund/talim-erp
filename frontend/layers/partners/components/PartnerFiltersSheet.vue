<script setup lang="ts">
/**
 * PartnerFiltersSheet — the partners list's filters on a phone.
 *
 * The phone bar holds the search and this square button, labelled with how
 * many filters are set. It opens a bottom sheet with EVERY filter, Status
 * included (on a desktop Status sits in the bar; here the bar has no room).
 *
 * Short closed sets — Status, Risk, MoU — are chips to tap. The long ones are
 * rows naming the current value; a row opens its field full screen
 * (`PartnerFilterPicker`), where a list of countries gets the whole height.
 *
 * Same DRAFT as the desktop popover (`usePartnerFilterDraft`): picks stay in
 * the sheet until Show partners applies them with one fetch; closing the sheet
 * any other way throws them out. Clear all empties the sheet; the search,
 * which sits beside the button, is left alone.
 */
import { PARTNER_SORT_OPTIONS } from '~~/layers/partners/constants/partner-sort'
import {
  MOU_OPTIONS,
  usePartnerFilterDraft,
  type PartnerFilterDraft,
} from '~~/layers/partners/composables/usePartnerFilterDraft'
import type { CatalogueKey } from '~~/layers/shared/types/catalogue'

const cat = useCataloguesStore()

onMounted(() => cat.ensureLoaded(['partnerStatus', 'riskLevel', 'partnerType', 'country', 'language', 'programArea', 'redFlag', 'tag']))

const open = ref(false)
const { draft, seed, clear, apply: applyDraft, activeCount, mouChoice } = usePartnerFilterDraft({ withStatus: true })

watch(open, (isOpen) => {
  if (isOpen) seed()
})

async function apply() {
  open.value = false
  await applyDraft()
}

/** A chip group's tap: pick the value, or release it when it is already picked. */
function toggle(field: 'status' | 'riskLevel', id: string) {
  draft[field] = draft[field] === id ? null : id
}

// ── Long fields: a row each, opening a full-screen picker ───────────────────
type FieldKey = Exclude<keyof PartnerFilterDraft, 'status' | 'riskLevel' | 'mouSigned'>
interface Option { id: string, name: string }
interface Field {
  key: FieldKey
  title: string
  multiple: boolean
  searchable: boolean
  items: () => Option[]
  /** What the row says when nothing is picked. */
  none: string
}

const catalogue = (key: CatalogueKey) => () => cat.options(key) as Option[]

const fields: Field[] = [
  { key: 'partnerTypeId', title: 'Partner type', multiple: false, searchable: false, items: catalogue('partnerType'), none: 'Any' },
  { key: 'countryIds', title: 'Country', multiple: true, searchable: true, items: catalogue('country'), none: 'Any' },
  { key: 'languageIds', title: 'Language', multiple: true, searchable: true, items: catalogue('language'), none: 'Any' },
  { key: 'servedProgramAreaIds', title: 'Served area', multiple: true, searchable: false, items: catalogue('programArea'), none: 'Any' },
  { key: 'judgedProgramAreaIds', title: 'Judged area', multiple: true, searchable: false, items: catalogue('programArea'), none: 'Any' },
  { key: 'redFlagIds', title: 'Red flag', multiple: true, searchable: false, items: catalogue('redFlag'), none: 'Any' },
  // Retired tags still picked need a labelled option to be released.
  { key: 'tagIds', title: 'Tag', multiple: true, searchable: true, items: () => cat.optionsForFilter('tag', draft.tagIds, []) as Option[], none: 'Any' },
  { key: 'sort', title: 'Order by', multiple: false, searchable: false, items: () => PARTNER_SORT_OPTIONS.map((o) => ({ id: o.value, name: o.label })), none: 'Default' },
]

function summary(f: Field): string {
  const value = draft[f.key]
  const ids = Array.isArray(value) ? value : value ? [value] : []
  if (!ids.length) return f.none
  const items = f.items()
  return ids.map((id) => items.find((o) => o.id === id)?.name ?? id).join(', ')
}

const activeField = ref<Field | null>(null)
const pickerOpen = computed({
  get: () => activeField.value != null,
  set: (isOpen) => { if (!isOpen) activeField.value = null },
})
const pickerValue = computed({
  get: () => (activeField.value ? draft[activeField.value.key] : null) as string | string[] | null,
  set: (value) => {
    if (activeField.value) (draft as Record<FieldKey, unknown>)[activeField.value.key] = value
  },
})
</script>

<template>
  <USlideover v-model:open="open" side="bottom" title="Filters" :ui="{ content: 'max-h-[90dvh]' }">
    <button
      type="button"
      data-test="partner-filters-phone-trigger"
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
        data-test="partner-filters-phone-count"
        class="absolute right-1 top-0.5 text-2xs font-semibold tabular-nums"
        aria-hidden="true"
      >{{ activeCount }}</span>
    </button>

    <template #body>
      <div class="flex flex-col gap-5">
        <div data-test="sheet-status" class="flex flex-col gap-2">
          <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">Status</span>
          <div class="flex flex-wrap gap-2">
            <UButton
              v-for="o in cat.options('partnerStatus')"
              :key="o.id"
              :label="o.name"
              :aria-pressed="String(draft.status === o.id)"
              :color="draft.status === o.id ? 'primary' : 'neutral'"
              :variant="draft.status === o.id ? 'solid' : 'outline'"
              size="lg"
              @click="toggle('status', o.id)"
            />
          </div>
        </div>

        <div data-test="sheet-risk" class="flex flex-col gap-2">
          <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">Risk level</span>
          <div class="flex flex-wrap gap-2">
            <UButton
              v-for="o in cat.options('riskLevel')"
              :key="o.id"
              :label="o.name"
              :aria-pressed="String(draft.riskLevel === o.id)"
              :color="draft.riskLevel === o.id ? 'primary' : 'neutral'"
              :variant="draft.riskLevel === o.id ? 'solid' : 'outline'"
              size="lg"
              @click="toggle('riskLevel', o.id)"
            />
          </div>
        </div>

        <div data-test="sheet-mou" class="flex flex-col gap-2">
          <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">MoU signed</span>
          <div class="flex flex-wrap gap-2">
            <UButton
              v-for="o in MOU_OPTIONS"
              :key="o.value"
              :label="o.label"
              :aria-pressed="String(mouChoice === o.value)"
              :color="mouChoice === o.value ? 'primary' : 'neutral'"
              :variant="mouChoice === o.value ? 'solid' : 'outline'"
              size="lg"
              @click="mouChoice = o.value"
            />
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
            <span data-test="sheet-row-title" class="text-[15px] font-medium text-surface-900 dark:text-surface-50">{{ f.title }}</span>
            <span
              data-test="sheet-row-value"
              class="ml-auto max-w-40 truncate text-sm text-surface-500 dark:text-surface-400"
            >{{ summary(f) }}</span>
            <UIcon name="i-lucide-chevron-right" class="size-4.5 shrink-0 text-surface-400" aria-hidden="true" />
          </button>
        </div>
      </div>

      <PartnerFilterPicker
        v-model:open="pickerOpen"
        v-model="pickerValue"
        :title="activeField?.title ?? ''"
        :items="activeField?.items() ?? []"
        :multiple="activeField?.multiple ?? false"
        :searchable="activeField?.searchable ?? false"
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
        <UButton data-test="sheet-apply" block size="lg" label="Show partners" class="flex-1" @click="apply" />
      </div>
    </template>
  </USlideover>
</template>
