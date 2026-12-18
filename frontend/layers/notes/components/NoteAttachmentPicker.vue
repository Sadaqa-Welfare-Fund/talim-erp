<script setup lang="ts">
/**
 * NoteAttachmentPicker — "Choose existing": documents already stored, offered as tiles to toggle in or out of the
 * note. Kept out of `NoteAttachmentsField` so the field stays readable.
 *
 * ANY RECORD'S DOCUMENT may be attached (the API accepts it), but the note's own record comes first: that is
 * where the photo or the quote being written about usually lives. One page of fifty, newest first, narrowed by a
 * search debounced at 300 ms; the grouping is done here, on what came back.
 *
 * SOFT ON 403, like the upload: a grant lost while composing toasts instead of navigating away from the draft.
 */
import type { Document, DocumentPage } from '~~/layers/documents/types/document'
import type { NoteOwnerKind } from '~~/layers/notes/types/note'
import { DOCUMENT_ROUTES } from '~~/layers/documents/constants/document-routes'
import { documentOwner } from '~~/layers/documents/constants/document-owner'
import { formatOf } from '~~/layers/documents/constants/document-format'

const props = defineProps<{
  owner: { kind: NoteOwnerKind, id: string }
  chosenIds: string[]
}>()
const emit = defineEmits<{ toggle: [document: Document] }>()

const PAGE = 50

const { formatBytes } = useAppFormatters()
const phone = useMediaQuery('(max-width: 767.98px)')

const search = ref('')
const documents = ref<Document[]>([])
const loading = ref(false)

async function load(term?: string) {
  loading.value = true
  try {
    const page = await useApi().get<DocumentPage>(
      DOCUMENT_ROUTES.list,
      { pageNumber: 1, pageSize: PAGE, ...(term ? { search: term } : {}) },
      { forbidden: 'soft' },
    )
    // A slower earlier answer must not overwrite a later search.
    if ((search.value.trim() || undefined) === term) documents.value = page.items
  }
  catch {
    // useApi already toasted; an empty grid with the search still usable is the right state to leave.
  }
  finally {
    loading.value = false
  }
}

onMounted(() => load())
watchDebounced(search, raw => load(raw.trim() || undefined), { debounce: 300 })

function onThisRecord(d: Document): boolean {
  const owner = documentOwner(d)
  return !!owner && owner.kind === props.owner.kind && owner.id === props.owner.id
}

const groups = computed(() => {
  const own = documents.value.filter(onThisRecord)
  const others = documents.value.filter(d => !onThisRecord(d))
  return [
    { key: 'own', label: 'This record', docs: own },
    { key: 'others', label: 'Other records', docs: others },
  ].filter(g => g.docs.length)
})

const chosen = computed(() => new Set(props.chosenIds))

function metaOf(d: Document): string {
  const owner = onThisRecord(d) ? null : documentOwner(d)?.name
  return [owner, formatOf(d.contentType).label, formatBytes(d.sizeBytes)].filter(Boolean).join(' · ')
}
</script>

<template>
  <div data-testid="note-attachment-picker" class="space-y-2 border border-surface-200 p-2 dark:border-surface-700">
    <UInput
      v-model="search"
      data-testid="picker-search"
      icon="i-lucide-search"
      placeholder="Search documents by title or file name"
      class="w-full"
      size="sm"
    />

    <div class="h-96 overflow-y-auto">
      <p v-if="!groups.length" class="px-2 py-8 text-center text-xs text-surface-400">
        {{ loading ? 'Loading documents…' : search.trim() ? 'No documents match this search.' : 'No documents yet.' }}
      </p>

      <section
        v-for="group in groups"
        :key="group.key"
        data-testid="picker-group"
        :data-group="group.key"
        class="mb-3"
      >
        <p class="sticky top-0 z-10 bg-white px-1 py-1 text-2xs font-semibold uppercase tracking-wide text-surface-400 dark:bg-surface-900">
          {{ group.label }}
        </p>

        <div :class="phone ? 'flex flex-col gap-1' : 'grid grid-cols-4 gap-2'">
          <button
            v-for="d in group.docs"
            :key="d.id"
            type="button"
            data-testid="picker-tile"
            :aria-pressed="chosen.has(d.id) ? 'true' : 'false'"
            class="relative flex min-w-0 border text-left transition"
            :class="[
              phone ? 'items-center gap-2 p-2' : 'flex-col',
              chosen.has(d.id)
                ? 'border-primary-500 ring-1 ring-primary-500'
                : 'border-surface-200 hover:border-surface-300 dark:border-surface-700 dark:hover:border-surface-600',
            ]"
            @click="emit('toggle', d)"
          >
            <div
              class="flex shrink-0 items-center justify-center overflow-hidden bg-surface-50 dark:bg-surface-800"
              :class="phone ? 'h-10 w-10' : 'h-20 w-full'"
            >
              <DocumentThumb :document="d" size="fill" />
            </div>
            <div class="min-w-0" :class="phone ? 'flex-1' : 'p-1.5'">
              <p class="truncate text-xs font-medium text-surface-800 dark:text-surface-200">{{ d.title }}</p>
              <p class="truncate text-2xs text-surface-400">{{ metaOf(d) }}</p>
            </div>
            <UIcon
              v-if="chosen.has(d.id)"
              name="i-lucide-circle-check"
              class="absolute right-1 top-1 text-sm text-primary-500"
            />
          </button>
        </div>
      </section>
    </div>
  </div>
</template>
