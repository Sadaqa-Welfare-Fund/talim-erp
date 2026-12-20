<script setup lang="ts">
/**
 * DocumentEditModal — change a document's metadata.
 *
 * FULL REPLACEMENT, ALWAYS. The endpoint replaces `title`, `documentTypeId` and
 * `description` together, and omitting the description CLEARS it. So every save
 * sends all three, including fields nobody touched — a form that sent only the
 * changed ones would silently erase a description whenever a title was
 * corrected. `UpdateDocumentPayload` types all three as required so a partial
 * save cannot even be expressed.
 *
 * NO FILE FIELD AND NO OWNER FIELD, and the form says so rather than leaving the
 * absence to be noticed. "Edit" invites the expectation that the file can be
 * swapped; the API has no endpoint for it, because a replacement is a new
 * document with its own identity and audit trail.
 *
 * DOES NOT WRITE. It emits a payload and the caller persists it — see D14. The
 * same form serves the list page and a record's panel, and those write through
 * DIFFERENT stores because a write reloads the reads it invalidates. A `scope`
 * prop would name the surface when the need is the store; emitting asks nothing
 * at all.
 *
 * The caller also owns `visible`: keeping the draft on a refusal only works if
 * the party that learns of the failure is the one deciding whether to close.
 *
 * The type select is filled from the catalogues DIRECTORY, which every caller
 * may read. The admin `/document-types` route needs `srm:catalogues.read`,
 * returns retired rows, and would put types in this list that nobody may choose.
 */
import { keepOpenOnOutsideClick } from '~~/layers/shared/utils/overlays'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'
import {
  DOCUMENT_TITLE_MAX,
  DOCUMENT_DESCRIPTION_MAX,
  type Document,
  type UpdateDocumentPayload,
} from '~~/layers/documents/types/document'

const props = withDefaults(
  defineProps<{ document: Document, saving?: boolean }>(),
  { saving: false },
)
const emit = defineEmits<{ submit: [payload: UpdateDocumentPayload] }>()

const visible = defineModel<boolean>('visible', { default: false })

// Full screen on a phone, confirm pinned to the bottom — see usePhoneSheet.
const { phone, sheet, confirm } = usePhoneSheet()

const cat = useCataloguesStore()

onMounted(() => cat.ensureLoaded(['documentType', 'tag']))

const form = reactive({ title: '', documentTypeId: '', description: '', tags: [] as string[] })
const errors = ref<{ title?: string, documentTypeId?: string }>({})

/**
 * Seeded from the document on every open rather than once on mount: the same
 * dialog instance serves whichever row was activated, and a stale draft from a
 * previous document would be the worst possible default here.
 */
function onShow() {
  form.title = props.document.title
  form.documentTypeId = props.document.documentType.id
  form.description = props.document.description ?? ''
  form.tags = props.document.tags.map(t => t.id)
  errors.value = {}
}

function validate(): boolean {
  const e: { title?: string, documentTypeId?: string } = {}
  if (!form.title.trim()) e.title = 'A title is required'
  else if (form.title.trim().length > DOCUMENT_TITLE_MAX) e.title = `At most ${DOCUMENT_TITLE_MAX} characters`
  if (!form.documentTypeId) e.documentTypeId = 'A type is required'
  errors.value = e
  return Object.keys(e).length === 0
}

function onSubmit() {
  if (props.saving || !validate()) return

  emit('submit', {
    title: form.title.trim(),
    documentTypeId: form.documentTypeId,
    // Empty becomes null, which is what CLEARS it. Sending `''` would store an
    // empty string where the API models absence as null.
    description: form.description.trim() || null,
    // ALWAYS sent, empty included: the PUT replaces the tags, and an omitted `tagIds` would clear them.
    tagIds: [...form.tags],
  })
  // Deliberately does NOT close. The caller closes on success and leaves this
  // open on a refusal — including a 409, when someone else saved first — so the
  // draft survives.
}
</script>

<template>
  <UModal
    v-model:open="visible"
    title="Edit document"
    v-bind="sheet"
    class="sm:max-w-[34rem]"
    :content="keepOpenOnOutsideClick"
    @enter="onShow"
  >
    <template #body>
      <form class="space-y-4" @submit.prevent="onSubmit">
        <!-- What cannot change, stated rather than merely absent. -->
        <div
          class="flex items-start gap-2 border border-surface-200 bg-surface-50 px-3 py-2.5 text-xs dark:border-surface-700 dark:bg-surface-900/50"
        >
          <UIcon name="i-lucide-lock" class="mt-0.5 text-xs text-surface-400" />
          <span class="text-surface-500 dark:text-surface-400">
            <span class="font-medium text-surface-700 dark:text-surface-300">{{ document.originalFileName }}</span>
            and its link to
            <span class="font-medium text-surface-700 dark:text-surface-300">{{ document.partner?.name ?? document.campaign?.name ?? document.project?.name ?? document.contact?.name ?? document.task?.name }}</span>
            cannot be changed — replacing a file means uploading a new document.
          </span>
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
            :initial="props.document.documentType"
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
          <!-- Emptying it is a real edit, not a no-op. Said out loud because the
               endpoint's full-replacement semantics are not guessable. -->
          <p class="text-2xs text-surface-400">
            Clearing this removes the description.
          </p>
        </div>

        <div class="flex flex-col gap-1">
          <!-- `initial` keeps the tags the document holds selectable even once retired: a retired tag may be KEPT,
               only not newly added, and a select that dropped it would drop it from the save. -->
          <CatalogueSelect
            v-model="form.tags"
            catalogue="tag"
            noun="tag"
            multiple
            label="Tags"
            :initial="props.document.tags"
            placeholder="No tags"
          />
        </div>
      </form>
    </template>
    <template #footer>
      <UButton v-if="!phone" color="neutral" variant="ghost" label="Cancel" @click="visible = false" />
      <UButton
        v-bind="confirm"
        label="Save Changes"
        icon="i-lucide-check"
        :loading="saving"
        @click="onSubmit"
      />
    </template>
  </UModal>
</template>
