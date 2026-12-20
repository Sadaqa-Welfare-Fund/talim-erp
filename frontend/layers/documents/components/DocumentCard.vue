<script setup lang="ts">
/**
 * DocumentCard — a document on a phone, where the table's columns would not fit: thumb, title, what it is,
 * who uploaded it, the download, and the notes it is attached to.
 *
 * TWO NOTE LINES at most, then "+N notes": the card is a row in a list, and the dialog holds the rest. Tapping a
 * note line opens the document ON that note (`open(noteId)`), so the reader lands where they tapped.
 *
 * `showOwner` names the record the document is filed against — on for the library, off inside a record's own
 * panel, where the owner is the page.
 */
import type { Document } from '~~/layers/documents/types/document'
import { contentUrl } from '~~/layers/documents/constants/document-routes'
import { documentOwner } from '~~/layers/documents/constants/document-owner'

const props = withDefaults(defineProps<{ document: Document, showOwner?: boolean }>(), { showOwner: false })
const emit = defineEmits<{ open: [noteId?: string] }>()

const NOTE_LINES = 2

const { timeAgo, formatBytes } = useAppFormatters()

const owner = computed(() => (props.showOwner ? documentOwner(props.document) : null))
const notes = computed(() => props.document.notes ?? [])
const shownNotes = computed(() => notes.value.slice(0, NOTE_LINES))
const moreNotes = computed(() => notes.value.length - shownNotes.value.length)
</script>

<template>
  <div data-testid="document-card" class="flex items-start gap-3 px-4 py-3">
    <DocumentThumb :document="document" />

    <div class="flex min-w-0 flex-1 flex-col gap-0.5">
      <button
        type="button"
        data-testid="document-card-open"
        class="truncate text-left text-[15px] font-semibold text-surface-900 dark:text-surface-50"
        @click="emit('open', undefined)"
      >
        {{ document.title }}
      </button>
      <span class="truncate text-[13px] text-surface-500 dark:text-surface-400">
        {{ document.documentType.name }}<template v-if="owner"> · {{ owner.name }}</template>
      </span>
      <span class="truncate text-2xs tabular-nums text-surface-400">
        {{ document.uploadedBy.name }} · {{ timeAgo(document.createdOnUtc) }} · {{ formatBytes(document.sizeBytes) }}
      </span>

      <div v-if="shownNotes.length" class="mt-1 flex flex-col gap-0.5">
        <button
          v-for="n in shownNotes"
          :key="n.id"
          type="button"
          data-testid="document-card-note"
          class="flex min-w-0 items-center gap-1.5 text-left text-xs text-surface-600 dark:text-surface-300"
          @click="emit('open', n.id)"
        >
          <UIcon name="i-lucide-sticky-note" class="shrink-0 text-2xs text-surface-400" />
          <span class="shrink-0 font-medium">{{ n.author.name }}</span>
          <span class="truncate text-surface-500 dark:text-surface-400">{{ n.body }}</span>
        </button>
        <span v-if="moreNotes > 0" data-testid="document-card-more-notes" class="text-2xs text-surface-400">+{{ moreNotes }} notes</span>
      </div>
    </div>

    <a
      :href="contentUrl(document.id)"
      :download="document.originalFileName"
      :aria-label="`Download ${document.originalFileName}`"
      class="-mr-2 inline-flex size-11 shrink-0 items-center justify-center text-surface-500 active:bg-surface-100 dark:text-surface-400 dark:active:bg-surface-700"
    >
      <UIcon name="i-lucide-download" class="size-5" aria-hidden="true" />
    </a>
  </div>
</template>
