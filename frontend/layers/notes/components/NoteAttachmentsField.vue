<script setup lang="ts">
/**
 * NoteAttachmentsField — the documents a new note carries: files picked from the device (uploaded when the note
 * is submitted) and documents already stored (chosen from `NoteAttachmentPicker`). At most ten, listed in the
 * order the note will show them.
 *
 * WHO SEES WHAT. The field needs a documents permission on top of writing the note — the API refuses
 * `documentIds` otherwise. Uploading needs `documents.manage`; choosing an existing document needs only to read
 * them (`canRead` is read OR manage, so a manager gets both).
 *
 * THE RECORD COMES FIRST. A new file is filed against the note's record, so until one is chosen there is nowhere
 * to put it, and the field says so instead of letting a caller pick files it cannot place.
 *
 * ONE DOCUMENT TYPE for every new file — the type is a property of the batch here, as it is on the documents
 * page's upload, and asked for only while a new file is listed.
 *
 * The field holds rows and nothing else: uploading is the composer's, at submit, so a cancelled note never
 * leaves stray documents behind.
 */
import type { NoteOwnerKind } from '~~/layers/notes/types/note'
import { attachmentRowKey, type NoteAttachmentRow } from '~~/layers/notes/types/note-attachment-row'
import type { Document } from '~~/layers/documents/types/document'
import { DOCUMENT_TITLE_MAX } from '~~/layers/documents/types/document'
import { ACCEPT_ATTRIBUTE, MAX_FILES, titleFromFileName, validateFile } from '~~/layers/documents/constants/document-file'
import { documentOwner } from '~~/layers/documents/constants/document-owner'
import { useSrmAccess } from '~~/layers/shared/composables/useSrmAccess'

const props = withDefaults(
  defineProps<{
    owner: { kind: NoteOwnerKind, id: string } | null
    disabled?: boolean
    /** Set by the composer after a failed submit. */
    typeError?: string
  }>(),
  { disabled: false, typeError: undefined },
)

const rows = defineModel<NoteAttachmentRow[]>('rows', { required: true })
const documentTypeId = defineModel<string | null>('documentTypeId', { default: null })

const toast = useAppToast()
const { formatBytes } = useAppFormatters()
const { canRead, canManage } = useSrmAccess()

const canUpload = computed(() => canManage('documents'))
const canChoose = computed(() => canRead('documents'))

const full = computed(() => rows.value.length >= MAX_FILES)
/** Nothing can be added — no record yet, a submit in flight, or the cap reached. */
const locked = computed(() => props.disabled || !props.owner)
const hasNew = computed(() => rows.value.some(r => r.kind === 'new'))

// ── Upload ──────────────────────────────────────────────────────────────────

const fileInput = ref<HTMLInputElement>()

/**
 * Adds picked files in order. A file the upload would refuse is turned away now, with its reason; the same file
 * twice is added once; past the cap each extra file says why it was left out.
 */
function addFiles(picked: File[]) {
  const next = [...rows.value]
  for (const file of picked) {
    const reason = validateFile(file)
    if (reason) {
      toast.warn(`${file.name} was not added`, reason)
      continue
    }
    if (next.some(r => r.kind === 'new' && r.file.name === file.name && r.file.size === file.size)) continue
    if (next.length >= MAX_FILES) {
      toast.warn(`${file.name} was not added`, `A note can carry at most ${MAX_FILES} documents.`)
      continue
    }
    next.push({ kind: 'new', key: attachmentRowKey(), file, title: titleFromFileName(file.name) })
  }
  rows.value = next
}

function onPick(event: Event) {
  const input = event.target as HTMLInputElement
  addFiles([...(input.files ?? [])])
  // Cleared, so picking the same file again after removing it still fires `change`.
  input.value = ''
}

function setTitle(key: string, title: string) {
  rows.value = rows.value.map(r => (r.key === key && r.kind === 'new' ? { ...r, title, titleError: undefined } : r))
}

function removeRow(key: string) {
  rows.value = rows.value.filter(r => r.key !== key)
}

// ── Choose existing ─────────────────────────────────────────────────────────

const picking = ref(false)
const chosenIds = computed(() => rows.value.flatMap(r => (r.kind === 'existing' ? [r.document.id] : [])))

function toggleDocument(d: Document) {
  if (chosenIds.value.includes(d.id)) {
    rows.value = rows.value.filter(r => !(r.kind === 'existing' && r.document.id === d.id))
    return
  }
  if (full.value) return
  rows.value = [...rows.value, { kind: 'existing', key: attachmentRowKey(), document: d }]
}

// A different record is a different "This record" group; the picker reopens on demand.
watch(() => props.owner?.id, () => { picking.value = false })

// ── Row presentation ────────────────────────────────────────────────────────

const STATUS: Record<string, { label: string, icon: string, tone: string }> = {
  waiting: { label: 'Waiting', icon: 'i-lucide-clock', tone: 'text-surface-400' },
  uploading: { label: 'Uploading', icon: 'i-lucide-loader-circle', tone: 'text-primary-500 animate-spin' },
  done: { label: 'Uploaded', icon: 'i-lucide-circle-check', tone: 'text-green-600 dark:text-green-400' },
  failed: { label: 'Failed', icon: 'i-lucide-circle-alert', tone: 'text-rose-600 dark:text-rose-400' },
}

function metaOfRow(row: NoteAttachmentRow): string {
  if (row.kind === 'new') return formatBytes(row.file.size)
  return [documentOwner(row.document)?.name, formatBytes(row.document.sizeBytes)].filter(Boolean).join(' · ')
}
</script>

<template>
  <div v-if="canChoose" data-testid="note-attachments-field" class="flex flex-col gap-2">
    <div class="flex flex-wrap items-center justify-between gap-2">
      <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">
        Attachments
        <span data-testid="attachments-count" class="ml-1 font-normal tabular-nums text-surface-400">{{ rows.length }} of {{ MAX_FILES }}</span>
      </span>
      <div class="flex items-center gap-1.5">
        <UButton
          v-if="canUpload"
          data-testid="attachments-upload"
          size="xs"
          color="neutral"
          variant="outline"
          icon="i-lucide-upload"
          label="Upload"
          :disabled="locked || full"
          @click="fileInput?.click()"
        />
        <UButton
          data-testid="attachments-choose"
          size="xs"
          color="neutral"
          :variant="picking ? 'soft' : 'outline'"
          icon="i-lucide-files"
          label="Choose existing"
          :disabled="locked || full"
          :aria-expanded="picking"
          @click="picking = !picking"
        />
      </div>
      <input
        v-if="canUpload"
        ref="fileInput"
        type="file"
        multiple
        class="hidden"
        :accept="ACCEPT_ATTRIBUTE"
        @change="onPick"
      >
    </div>

    <p v-if="!owner" class="text-2xs text-surface-400">Choose what the note is about first.</p>

    <ul v-if="rows.length" class="divide-y divide-surface-100 border border-surface-200 dark:divide-surface-700 dark:border-surface-700">
      <li
        v-for="row in rows"
        :key="row.key"
        data-testid="attachment-row"
        :data-kind="row.kind"
        class="flex items-center gap-2 px-2 py-1.5"
      >
        <PickedFileThumb v-if="row.kind === 'new'" :file="row.file" size="md" />
        <DocumentThumb v-else :document="row.document" size="md" />

        <div class="min-w-0 flex-1">
          <template v-if="row.kind === 'new'">
            <UInput
              :model-value="row.title"
              size="xs"
              class="w-full"
              :maxlength="DOCUMENT_TITLE_MAX"
              :disabled="disabled"
              :aria-label="`Title for ${row.file.name}`"
              :color="row.titleError ? 'error' : undefined"
              :highlight="!!row.titleError"
              @update:model-value="(v: string | number) => setTitle(row.key, String(v ?? ''))"
            />
            <p class="mt-0.5 truncate text-2xs text-surface-400">{{ row.file.name }} · {{ metaOfRow(row) }}</p>
            <p v-if="row.titleError" class="app-invalid text-2xs text-rose-600 dark:text-rose-400">{{ row.titleError }}</p>
            <p v-if="row.status?.state === 'failed' && row.status.error" class="text-2xs text-rose-600 dark:text-rose-400">
              {{ row.status.error }}
            </p>
          </template>
          <template v-else>
            <p class="truncate text-xs font-medium text-surface-800 dark:text-surface-200">{{ row.document.title }}</p>
            <p class="truncate text-2xs text-surface-400">{{ metaOfRow(row) }}</p>
          </template>
        </div>

        <span
          v-if="row.kind === 'new' && row.status"
          class="mt-1 inline-flex shrink-0 items-center gap-1 text-2xs"
          :title="STATUS[row.status.state]!.label"
        >
          <UIcon :name="STATUS[row.status.state]!.icon" :class="STATUS[row.status.state]!.tone" />
          <span class="text-surface-500">{{ STATUS[row.status.state]!.label }}</span>
        </span>

        <UButton
          data-testid="attachment-remove"
          size="xs"
          color="neutral"
          variant="ghost"
          icon="i-lucide-x"
          :aria-label="`Remove ${row.kind === 'new' ? row.title || row.file.name : row.document.title}`"
          :disabled="disabled"
          @click="removeRow(row.key)"
        />
      </li>
    </ul>

    <div v-if="hasNew" data-testid="attachments-type">
      <CatalogueSelect
        v-model="documentTypeId"
        catalogue="documentType"
        noun="document type"
        label="Type for new files"
        required
        placeholder="Select a type"
        :disabled="disabled"
        :invalid="!!typeError"
      />
      <p v-if="typeError" class="app-invalid mt-0.5 text-2xs text-rose-600 dark:text-rose-400">{{ typeError }}</p>
    </div>

    <NoteAttachmentPicker
      v-if="picking && owner && !locked"
      :owner="owner"
      :chosen-ids="chosenIds"
      @toggle="toggleDocument"
    />
  </div>
</template>
