<script setup lang="ts">
/**
 * NoteFiltersSheet — the notes feed's filters on a phone.
 *
 * The phone bar holds the search and this square button, labelled with how
 * many filters are set. It opens a bottom sheet with EVERY filter: on a
 * desktop the record and the tags sit in the bar and the author and window in
 * the popover; here the bar has no room.
 *
 * THE RECORD IS STILL TWO STEPS, for the reason `NoteOwnerFilter` gives: one
 * kind, so one owner array, so the empty cross-kind AND is unreachable. The
 * kind is a chip to tap (tap the picked one again to clear it); the record
 * picker appears once a kind is picked, and switching kind drops the record.
 * A kind with no record applies nothing — the endpoint has no kind filter.
 *
 * Tags are a row naming the current value, opening a full-screen picker
 * (`PartnerFilterPicker`). Author and the written-between window sit in place.
 *
 * A DRAFT, unlike the desktop controls, which apply live: picks stay in the
 * sheet until Show notes applies them with one fetch; closing the sheet any
 * other way throws them out. Clear all empties the sheet; the search is left
 * alone.
 */
import PartnerFilterPicker from '~~/layers/partners/components/PartnerFilterPicker.vue'
import { useNotesListStore } from '~~/layers/notes/stores/useNotesListStore'
import { NOTE_OWNER_KINDS } from '~~/layers/notes/constants/note-owner'
import type { NoteOwnerKind } from '~~/layers/notes/types/note'

const store = useNotesListStore()
const cat = useCataloguesStore()
const { toIsoDate } = useAppFormatters()

onMounted(() => cat.ensureLoaded(['tag']))

const open = ref(false)

interface Draft {
  kind: NoteOwnerKind | null
  ownerId: string | undefined
  tagIds: string[]
  authorUserId: string | undefined
  createdFrom: Date | null
  createdTo: Date | null
}

const draft = reactive<Draft>({
  kind: null, ownerId: undefined, tagIds: [], authorUserId: undefined, createdFrom: null, createdTo: null,
})

function seed() {
  draft.kind = store.owner?.kind ?? null
  draft.ownerId = store.owner?.id
  draft.tagIds = [...store.tagIds]
  draft.authorUserId = store.authorUserId ?? undefined
  draft.createdFrom = store.createdFrom ? new Date(store.createdFrom) : null
  draft.createdTo = store.createdTo ? new Date(store.createdTo) : null
}

function clear() {
  draft.kind = null
  draft.ownerId = undefined
  draft.tagIds = []
  draft.authorUserId = undefined
  draft.createdFrom = null
  draft.createdTo = null
}

watch(open, (isOpen) => {
  if (isOpen) seed()
})

/** Tapping the picked kind clears it; any switch drops the record. */
function pickKind(kind: NoteOwnerKind) {
  draft.kind = draft.kind === kind ? null : kind
  draft.ownerId = undefined
}

// `toIsoDate`, never `toISOString()`: see `NoteFilters` — the UTC day shifts
// every filter back one for a caller east of UTC.
async function apply() {
  open.value = false
  store.owner = draft.kind && draft.ownerId ? { kind: draft.kind, id: draft.ownerId } : null
  store.tagIds = [...draft.tagIds]
  store.authorUserId = draft.authorUserId ?? null
  store.createdFrom = draft.createdFrom ? toIsoDate(draft.createdFrom) : null
  store.createdTo = draft.createdTo ? toIsoDate(draft.createdTo) : null
  await store.applyFilters()
}

/** What is APPLIED, not the draft: the button speaks for the feed on screen. */
const activeCount = computed(() => {
  let n = 0
  if (store.owner) n++
  if (store.tagIds.length) n++
  if (store.authorUserId) n++
  if (store.createdFrom || store.createdTo) n++
  return n
})

// Retired tags still picked need a labelled option to be released.
const tagItems = computed(() => cat.optionsForFilter('tag', draft.tagIds, []) as { id: string, name: string }[])
const tagSummary = computed(() =>
  draft.tagIds.length
    ? draft.tagIds.map((id) => tagItems.value.find((o) => o.id === id)?.name ?? id).join(', ')
    : 'Any',
)

const tagsOpen = ref(false)
const tagsValue = computed({
  get: () => draft.tagIds,
  set: (value) => { draft.tagIds = (value ?? []) as string[] },
})
</script>

<template>
  <USlideover v-model:open="open" side="bottom" title="Filters" :ui="{ content: 'max-h-[90dvh]' }">
    <button
      type="button"
      data-test="note-filters-phone-trigger"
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
        data-test="note-filters-phone-count"
        class="absolute right-1 top-0.5 text-2xs font-semibold tabular-nums"
        aria-hidden="true"
      >{{ activeCount }}</span>
    </button>

    <template #body>
      <div class="flex flex-col gap-5">
        <div class="flex flex-col gap-2">
          <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">Written about</span>
          <div data-test="sheet-kind" class="grid grid-cols-3 gap-2">
            <UButton
              v-for="k in NOTE_OWNER_KINDS"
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

        <UserPicker v-model:user-id="draft.authorUserId" label="Author" />

        <div data-test="sheet-window" class="flex flex-col gap-2">
          <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">Written between</span>
          <div class="grid grid-cols-2 gap-2">
            <AppDatePicker v-model="draft.createdFrom" placeholder="Any start" show-button-bar />
            <AppDatePicker v-model="draft.createdTo" placeholder="Any end" show-button-bar />
          </div>
        </div>

        <div class="flex flex-col">
          <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">More</span>
          <button
            type="button"
            data-test="sheet-row"
            class="flex min-h-13 w-full items-center gap-3 border-b border-surface-200 text-left dark:border-surface-700"
            @click="tagsOpen = true"
          >
            <span class="text-[15px] font-medium text-surface-900 dark:text-surface-50">Tags</span>
            <span class="ml-auto max-w-40 truncate text-sm text-surface-500 dark:text-surface-400">{{ tagSummary }}</span>
            <UIcon name="i-lucide-chevron-right" class="size-4.5 shrink-0 text-surface-400" aria-hidden="true" />
          </button>
        </div>
      </div>

      <PartnerFilterPicker
        v-model:open="tagsOpen"
        v-model="tagsValue"
        title="Tags"
        :items="tagItems"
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
        <UButton data-test="sheet-apply" block size="lg" label="Show notes" class="flex-1" @click="apply" />
      </div>
    </template>
  </USlideover>
</template>
