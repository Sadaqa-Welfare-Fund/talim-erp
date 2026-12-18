<script setup lang="ts">
/**
 * DocumentFiltersSheet — the documents list's filters on a phone.
 *
 * The phone bar holds the search and this square button, labelled with how
 * many filters are set. It opens a bottom sheet with EVERY filter: on a
 * desktop the record, type and tags sit in the bar and the uploader and window
 * in the popover; here the bar has no room.
 *
 * THE RECORD IS STILL TWO STEPS, for the reason `DocumentOwnerFilter` gives:
 * one kind, so one owner array, so the cross-kind OR is unreachable. The kind
 * is a chip to tap (tap the picked one again to clear it); the record picker
 * appears once a kind is picked, and switching kind drops the record. A kind
 * with no record applies nothing — the endpoint has no kind filter.
 *
 * Type and Tags are rows naming the current value, each opening a full-screen
 * picker (`PartnerFilterPicker`). Uploader and the window sit in place.
 *
 * A DRAFT, unlike the desktop controls, which apply live: picks stay in the
 * sheet until Show documents applies them with one fetch; closing the sheet
 * any other way throws them out. Clear all empties the sheet; the search is
 * left alone.
 */
import PartnerFilterPicker from '~~/layers/partners/components/PartnerFilterPicker.vue'
import { useDocumentsListStore } from '~~/layers/documents/stores/useDocumentsListStore'
import { DOCUMENT_OWNER_KINDS } from '~~/layers/documents/constants/document-owner'
import type { DocumentOwnerKind } from '~~/layers/documents/types/document'

const store = useDocumentsListStore()
const cat = useCataloguesStore()
const { toIsoDate } = useAppFormatters()

onMounted(() => cat.ensureLoaded(['documentType', 'tag']))

const open = ref(false)

interface Draft {
  kind: DocumentOwnerKind | null
  ownerId: string | undefined
  documentTypeIds: string[]
  tagIds: string[]
  uploadedByUserId: string | undefined
  createdFrom: Date | null
  createdTo: Date | null
}

const draft = reactive<Draft>({
  kind: null,
  ownerId: undefined,
  documentTypeIds: [],
  tagIds: [],
  uploadedByUserId: undefined,
  createdFrom: null,
  createdTo: null,
})

function seed() {
  draft.kind = store.owner?.kind ?? null
  draft.ownerId = store.owner?.id
  draft.documentTypeIds = [...store.documentTypeIds]
  draft.tagIds = [...store.tagIds]
  draft.uploadedByUserId = store.uploadedByUserId ?? undefined
  draft.createdFrom = store.createdFrom ? new Date(store.createdFrom) : null
  draft.createdTo = store.createdTo ? new Date(store.createdTo) : null
}

function clear() {
  draft.kind = null
  draft.ownerId = undefined
  draft.documentTypeIds = []
  draft.tagIds = []
  draft.uploadedByUserId = undefined
  draft.createdFrom = null
  draft.createdTo = null
}

watch(open, (isOpen) => {
  if (isOpen) seed()
})

/** Tapping the picked kind clears it; any switch drops the record. */
function pickKind(kind: DocumentOwnerKind) {
  draft.kind = draft.kind === kind ? null : kind
  draft.ownerId = undefined
}

// `toIsoDate`, never `toISOString()`: see `DocumentFilters` — the UTC day
// shifts every filter back one for a caller east of UTC.
async function apply() {
  open.value = false
  store.owner = draft.kind && draft.ownerId ? { kind: draft.kind, id: draft.ownerId } : null
  store.documentTypeIds = [...draft.documentTypeIds]
  store.tagIds = [...draft.tagIds]
  store.uploadedByUserId = draft.uploadedByUserId ?? null
  store.createdFrom = draft.createdFrom ? toIsoDate(draft.createdFrom) : null
  store.createdTo = draft.createdTo ? toIsoDate(draft.createdTo) : null
  await store.applyFilters()
}

/** What is APPLIED, not the draft: the button speaks for the list on screen. */
const activeCount = computed(() => {
  let n = 0
  if (store.owner) n++
  if (store.documentTypeIds.length) n++
  if (store.tagIds.length) n++
  if (store.uploadedByUserId) n++
  if (store.createdFrom || store.createdTo) n++
  return n
})

type Option = { id: string, name: string }

const typeItems = computed(() => cat.options('documentType') as Option[])
// Retired tags still picked need a labelled option to be released.
const tagItems = computed(() => cat.optionsForFilter('tag', draft.tagIds, []) as Option[])

function summary(ids: string[], items: Option[]) {
  return ids.length ? ids.map((id) => items.find((o) => o.id === id)?.name ?? id).join(', ') : 'Any'
}

/** One full-screen picker, pointed at whichever row was tapped. */
const picking = ref<'type' | 'tags' | null>(null)
const pickerOpen = computed({
  get: () => picking.value != null,
  set: (v) => { if (!v) picking.value = null },
})
const pickerItems = computed(() => (picking.value === 'type' ? typeItems.value : tagItems.value))
const pickerValue = computed({
  get: () => (picking.value === 'type' ? draft.documentTypeIds : draft.tagIds),
  set: (value) => {
    const ids = (value ?? []) as string[]
    if (picking.value === 'type') draft.documentTypeIds = ids
    else draft.tagIds = ids
  },
})

const rows = computed(() => [
  { key: 'type' as const, label: 'Type', value: summary(draft.documentTypeIds, typeItems.value) },
  { key: 'tags' as const, label: 'Tags', value: summary(draft.tagIds, tagItems.value) },
])
</script>

<template>
  <USlideover v-model:open="open" side="bottom" title="Filters" :ui="{ content: 'max-h-[90dvh]' }">
    <button
      type="button"
      data-test="document-filters-phone-trigger"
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
        data-test="document-filters-phone-count"
        class="absolute right-1 top-0.5 text-2xs font-semibold tabular-nums"
        aria-hidden="true"
      >{{ activeCount }}</span>
    </button>

    <template #body>
      <div class="flex flex-col gap-5">
        <div class="flex flex-col gap-2">
          <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">Attached to</span>
          <div data-test="sheet-kind" class="grid grid-cols-3 gap-2">
            <UButton
              v-for="k in DOCUMENT_OWNER_KINDS"
              :key="k.kind"
              :label="k.name"
              :aria-pressed="String(draft.kind === k.kind)"
              :color="draft.kind === k.kind ? 'primary' : 'neutral'"
              :variant="draft.kind === k.kind ? 'solid' : 'outline'"
              size="lg"
              block
              @click="pickKind(k.kind)"
            />
          </div>
          <div v-if="draft.kind" data-test="sheet-record" class="[&_label]:hidden">
            <ContactPartnerPicker v-if="draft.kind === 'partner'" v-model:partner-id="draft.ownerId" />
            <ProjectCampaignPicker v-else-if="draft.kind === 'campaign'" v-model:campaign-id="draft.ownerId" />
            <ProjectPicker v-else-if="draft.kind === 'project'" v-model:project-id="draft.ownerId" />
            <ContactPicker v-else-if="draft.kind === 'contact'" v-model:contact-id="draft.ownerId" />
            <TaskPicker v-else v-model:task-id="draft.ownerId" />
          </div>
        </div>

        <div class="flex flex-col">
          <button
            v-for="r in rows"
            :key="r.key"
            type="button"
            data-test="sheet-row"
            class="flex min-h-13 w-full items-center gap-3 border-b border-surface-200 text-left dark:border-surface-700"
            @click="picking = r.key"
          >
            <span class="text-[15px] font-medium text-surface-900 dark:text-surface-50">{{ r.label }}</span>
            <span class="ml-auto max-w-40 truncate text-sm text-surface-500 dark:text-surface-400">{{ r.value }}</span>
            <UIcon name="i-lucide-chevron-right" class="size-4.5 shrink-0 text-surface-400" aria-hidden="true" />
          </button>
        </div>

        <UserPicker v-model:user-id="draft.uploadedByUserId" label="Uploaded by" />

        <div data-test="sheet-window" class="flex flex-col gap-2">
          <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">Uploaded between</span>
          <div class="grid grid-cols-2 gap-2">
            <AppDatePicker v-model="draft.createdFrom" placeholder="Any start" show-button-bar />
            <AppDatePicker v-model="draft.createdTo" placeholder="Any end" show-button-bar />
          </div>
        </div>
      </div>

      <PartnerFilterPicker
        v-model:open="pickerOpen"
        v-model="pickerValue"
        :title="picking === 'type' ? 'Type' : 'Tags'"
        :items="pickerItems"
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
        <UButton data-test="sheet-apply" block size="lg" label="Show documents" class="flex-1" @click="apply" />
      </div>
    </template>
  </USlideover>
</template>
