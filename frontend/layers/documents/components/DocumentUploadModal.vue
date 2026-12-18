<script setup lang="ts">
/**
 * DocumentUploadModal — upload a document from a dialog, without leaving the
 * page.
 *
 * Follows `NoteCreateModal` / `TaskCreateModal`: reset on `@enter`, a two-step
 * owner picker with both halves required, a submit that KEEPS THE DRAFT on
 * failure, and no navigation on success — the opener refreshes its own list.
 *
 * TWO MODES, the shape `TaskCreateModal` set:
 *
 *   LOCKED — given an owner, it is shown as a read-only banner and forced into
 *   the payload. How a record's panel uses it: there the owner is the page you
 *   are standing on, and a picker would ask a question already answered.
 *
 *   OPEN — given none, `DocumentOwnerPicker` asks for the kind and the record.
 *   How `/documents` uses it.
 *
 * DOES NOT WRITE. It emits a payload and the caller persists it — see D14. The
 * list page and a panel write through DIFFERENT stores, because a write reloads
 * the reads it invalidates; emitting means this form never has to know which.
 *
 * The caller also owns `visible`: keeping the file and every field on a refusal
 * only works if the party that learns of the failure decides whether to close.
 * Re-picking a file after a server rejection is the most annoying thing this
 * dialog could ask for.
 *
 * THE FILE IS CHECKED BEFORE IT IS SENT, and that is the one thing here the
 * reference implementation gets wrong. The server refuses correctly but only
 * after streaming the whole body, so an oversized file costs the caller the
 * entire upload before the rejection. See `document-file.ts` for why the limit
 * reserves headroom.
 *
 * NO TITLE PREFILL from the file name. The title is a human label for the
 * document; the file name is stored separately and shown wherever it matters.
 */
import { keepOpenOnOutsideClick } from '~~/layers/shared/utils/overlays'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'
import {
  DOCUMENT_TITLE_MAX,
  DOCUMENT_DESCRIPTION_MAX,
  type DocumentOwnerKind,
} from '~~/layers/documents/types/document'
import { DOCUMENT_OWNER_META } from '~~/layers/documents/constants/document-owner'
import {
  ACCEPT_ATTRIBUTE,
  ACCEPTED_LABEL,
  MAX_FILE_LABEL,
  validateFile,
} from '~~/layers/documents/constants/document-file'

const props = withDefaults(
  defineProps<{
    /** Both or neither: given → locked banner, omitted → the owner picker. */
    ownerKind?: DocumentOwnerKind
    ownerId?: string
    ownerName?: string
    saving?: boolean
  }>(),
  { ownerKind: undefined, ownerId: undefined, ownerName: undefined, saving: false },
)

const emit = defineEmits<{
  submit: [payload: {
    file: File
    title: string
    documentTypeId: string
    description: string | null
    owner: { kind: DocumentOwnerKind, id: string }
    tagIds: string[]
  }]
}>()

const visible = defineModel<boolean>('visible', { default: false })

// Full screen on a phone, confirm pinned to the bottom — see usePhoneSheet.
const { phone, sheet, confirm } = usePhoneSheet()

const cat = useCataloguesStore()
const { formatBytes } = useAppFormatters()

/** Locked when an owner arrived with the props. */
const isLocked = computed(() => !!props.ownerKind && !!props.ownerId)

const lockedOwner = computed(() => {
  if (!props.ownerKind) return null
  const meta = DOCUMENT_OWNER_META[props.ownerKind]
  return { icon: meta.icon, name: props.ownerName || meta.fallback }
})

onMounted(() => cat.ensureLoaded(['documentType', 'tag']))

const file = ref<File | null>(null)
const fileError = ref<string | null>(null)
const form = reactive({ title: '', documentTypeId: '', description: '', tags: [] as string[] })
// `picked*`, NOT `ownerKind`/`ownerId`: those are the LOCKED mode's props, and
// a ref sharing the name shadows the prop in the template — a collision that
// misbehaves silently rather than failing.
const pickedKind = ref<DocumentOwnerKind | null>(null)
const pickedId = ref<string | undefined>(undefined)
const errors = ref<{ title?: string, documentTypeId?: string, kind?: boolean, owner?: boolean }>({})

const fileInput = ref<HTMLInputElement>()

function onShow() {
  file.value = null
  fileError.value = null
  form.title = ''
  form.documentTypeId = ''
  form.description = ''
  form.tags = []
  pickedKind.value = null
  pickedId.value = undefined
  errors.value = {}
  if (fileInput.value) fileInput.value.value = ''
}

/**
 * A plain `<input type="file">` behind our own button rather than PrimeVue's
 * `FileUpload`. That component carries its own upload button, progress bar and
 * `customUpload` plumbing for a request it must not make — the file is submitted
 * with the rest of the form, by the dialog's footer. Borrowing it would mean
 * configuring most of it off.
 */
function onPick(event: Event) {
  const picked = (event.target as HTMLInputElement).files?.[0] ?? null
  if (!picked) return

  const reason = validateFile(picked)
  if (reason) {
    // Refused here, so nothing is uploaded. Clear the input too, or the browser
    // keeps showing a file the form no longer holds.
    file.value = null
    fileError.value = reason
    if (fileInput.value) fileInput.value.value = ''
    return
  }
  file.value = picked
  fileError.value = null
}

function validate(): boolean {
  const e: typeof errors.value = {}
  if (!form.title.trim()) e.title = 'A title is required'
  else if (form.title.trim().length > DOCUMENT_TITLE_MAX) e.title = `At most ${DOCUMENT_TITLE_MAX} characters`
  if (!form.documentTypeId) e.documentTypeId = 'A type is required'
  // Only in OPEN mode: a locked owner arrived with the props and cannot be wrong.
  if (!isLocked.value) {
    if (!pickedKind.value) e.kind = true
    else if (!pickedId.value) e.owner = true
  }
  errors.value = e

  if (!file.value) fileError.value = 'Choose a file to upload'
  return Object.keys(e).length === 0 && !!file.value
}

function onSubmit() {
  if (props.saving || !validate()) return

  emit('submit', {
    file: file.value!,
    title: form.title,
    documentTypeId: form.documentTypeId,
    // Empty becomes null — the API models absence as null, and an empty string
    // would store one.
    description: form.description.trim() || null,
    owner: isLocked.value
      ? { kind: props.ownerKind!, id: props.ownerId! }
      : { kind: pickedKind.value!, id: pickedId.value! },
    // Copied, so the form's array is not the payload's.
    tagIds: [...form.tags],
  })
  // Deliberately does NOT close. The caller closes on success and leaves this
  // open on a refusal, so EVERYTHING survives — the file included. The likeliest
  // rejection is a file whose bytes are not the format its name claimed, which
  // says nothing about the other fields.
}
</script>

<template>
  <UModal
    v-model:open="visible"
    title="Upload document"
    v-bind="sheet"
    class="sm:max-w-[36rem]"
    :content="keepOpenOnOutsideClick"
    @enter="onShow"
  >
    <template #body>
      <form class="space-y-4" @submit.prevent="onSubmit">
        <!-- LOCKED: the owner as a banner. The panel already answered this. -->
        <div
          v-if="isLocked && lockedOwner"
          class="flex items-center gap-2 border border-primary-200 bg-primary-50 px-3 py-2.5 text-[13px] dark:border-primary-900/50 dark:bg-primary-950/30"
        >
          <UIcon name="i-lucide-lock" class="text-xs text-primary-500 dark:text-primary-400" />
          <span class="text-surface-500 dark:text-surface-400">Attaching to</span>
          <UIcon :name="lockedOwner.icon" class="text-xs text-surface-400" />
          <span class="font-semibold text-surface-800 dark:text-surface-200">{{ lockedOwner.name }}</span>
        </div>

        <!-- OPEN: the owner FIRST. There is no endpoint for an unowned document and
             no way to attach one afterwards, so it is asked for before the file
             rather than presented as an afterthought. -->
        <DocumentOwnerPicker
          v-else
          v-model:kind="pickedKind"
          v-model:owner-id="pickedId"
          :kind-invalid="!!errors.kind"
          :owner-invalid="!!errors.owner"
        />

        <div class="flex flex-col gap-1">
          <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">File *</label>

          <input
            ref="fileInput"
            type="file"
            class="hidden"
            :accept="ACCEPT_ATTRIBUTE"
            @change="onPick"
          >

          <div
            class="flex items-center gap-3 border border-dashed px-3 py-3"
            :class="fileError
              ? 'border-rose-300 dark:border-rose-800'
              : 'border-surface-300 dark:border-surface-600'"
          >
            <UButton
              color="neutral"
              variant="outline"
              label="Choose File"
              icon="i-lucide-paperclip"
              type="button"
              @click="fileInput?.click()"
            />
            <div v-if="file" class="flex min-w-0 items-center gap-2">
              <PickedFileThumb :file="file" size="xs" />
              <span class="truncate text-[13px] text-surface-700 dark:text-surface-300">{{ file.name }}</span>
              <span class="shrink-0 text-2xs tabular-nums text-surface-400">{{ formatBytes(file.size) }}</span>
            </div>
            <span v-else class="text-xs text-surface-400">No file chosen</span>
          </div>

          <small v-if="fileError" class="text-rose-500">{{ fileError }}</small>
          <!-- Stated before a file is picked, so the constraint is known rather
               than discovered by being refused. -->
          <p v-else class="text-2xs text-surface-400">
            {{ ACCEPTED_LABEL }} up to {{ MAX_FILE_LABEL }}.
          </p>
        </div>

        <div class="flex flex-col gap-1">
          <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Title *</label>
          <UInput
            v-model="form.title"
            :maxlength="DOCUMENT_TITLE_MAX"
            :color="errors.title ? 'error' : undefined"
            :highlight="!!errors.title"
            placeholder="Signed MoU 2026"
          />
          <small v-if="errors.title" class="text-rose-500">{{ errors.title }}</small>
        </div>

        <div class="flex flex-col gap-1">
          <CatalogueSelect
            v-model="form.documentTypeId"
            catalogue="documentType"
            noun="document type"
            label="Type"
            required
            placeholder="Select a type"
            :invalid="!!errors.documentTypeId"
          />
          <small v-if="errors.documentTypeId" class="text-rose-500">{{ errors.documentTypeId }}</small>
        </div>

        <div class="flex flex-col gap-1">
          <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Description</label>
          <UTextarea
            v-model="form.description"
            :rows="3"
            autoresize
            :maxlength="DOCUMENT_DESCRIPTION_MAX"
            placeholder="Countersigned copy received 12 July…"
          />
          <span class="self-end text-2xs tabular-nums text-surface-400">
            {{ form.description.length }} / {{ DOCUMENT_DESCRIPTION_MAX }}
          </span>
        </div>

        <div class="flex flex-col gap-1">
          <CatalogueSelect
            v-model="form.tags"
            catalogue="tag"
            noun="tag"
            multiple
            label="Tags"
            placeholder="No tags"
          />
        </div>
      </form>
    </template>
    <template #footer>
      <UButton v-if="!phone" color="neutral" variant="ghost" label="Cancel" @click="visible = false" />
      <UButton
        v-bind="confirm"
        label="Upload"
        icon="i-lucide-upload"
        :loading="saving"
        @click="onSubmit"
      />
    </template>
  </UModal>
</template>
