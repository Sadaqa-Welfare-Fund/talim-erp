<script setup lang="ts">
/**
 * NoteAttachmentDialog — one attachment of a note, opened from its chip: the preview, what it is and the
 * download. Read-only: a note's attachments are fixed at creation, and the document's own actions (edit,
 * delete) live on the documents surface, not here.
 */
import { keepOpenOnOutsideClick } from '~~/layers/shared/utils/overlays'
import type { NoteAttachment } from '~~/layers/notes/types/note'
import { contentUrl } from '~~/layers/documents/constants/document-routes'
import { formatOf } from '~~/layers/documents/constants/document-format'
import { entity } from '~~/layers/shared/theme/tokens'

const props = defineProps<{ attachment: NoteAttachment | null }>()
const open = defineModel<boolean>('open', { default: false })

const { formatBytes } = useAppFormatters()
const format = computed(() => (props.attachment ? formatOf(props.attachment.contentType) : null))
</script>

<template>
  <UModal
    v-model:open="open"
    :title="attachment?.title ?? 'Attachment'"
    class="sm:max-w-[46rem]"
    :content="keepOpenOnOutsideClick"
  >
    <template #body>
      <div v-if="attachment" data-testid="note-attachment-dialog" class="space-y-4">
        <DocumentPreview :document="attachment" />

        <dl class="grid grid-cols-1 gap-x-6 gap-y-3 border-t border-surface-100 pt-4 sm:grid-cols-2 dark:border-surface-700">
          <div>
            <dt class="text-2xs font-semibold uppercase tracking-wide text-surface-400">Type</dt>
            <dd class="mt-1">
              <span class="inline-flex items-center px-2 py-0.5 text-2xs font-medium" :class="entity.documents">
                {{ attachment.documentType.name }}
              </span>
            </dd>
          </div>
          <div>
            <dt class="text-2xs font-semibold uppercase tracking-wide text-surface-400">File</dt>
            <dd class="mt-1 text-[13px] text-surface-700 dark:text-surface-300">
              {{ formatBytes(attachment.sizeBytes) }}
              <span class="text-surface-400">· {{ format?.label }}</span>
            </dd>
          </div>
        </dl>
      </div>
    </template>

    <template #footer>
      <div class="flex w-full justify-end gap-2">
        <UButton color="neutral" variant="ghost" label="Close" @click="open = false" />
        <UButton
          v-if="attachment"
          icon="i-lucide-download"
          label="Download"
          :to="contentUrl(attachment.id)"
          :download="attachment.originalFileName"
          external
        />
      </div>
    </template>
  </UModal>
</template>
