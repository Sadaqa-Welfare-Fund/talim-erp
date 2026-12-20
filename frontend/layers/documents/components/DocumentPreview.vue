<script setup lang="ts">
/**
 * DocumentPreview — a document's bytes, as far as the browser may show them. Shared by the document details
 * dialog and the note attachment dialog, so both preview a file the same way.
 *
 * IMAGES ONLY render inline (see `isPreviewable`): the content response carries `Content-Disposition:
 * attachment`, which an `<img>` ignores and a navigation honours. Everything else — and an image whose bytes
 * fail to load — shows the file card, stated as a fact rather than an error, with the download.
 *
 * Takes the five fields it reads rather than a `Document`, so a `NoteAttachment` fits too.
 */
import { contentUrl } from '~~/layers/documents/constants/document-routes'
import { fileIconOf, formatOf, isPreviewable } from '~~/layers/documents/constants/document-format'

const props = defineProps<{
  document: { id: string, title: string, originalFileName: string, contentType: string, sizeBytes: number }
}>()

const { formatBytes } = useAppFormatters()

const format = computed(() => formatOf(props.document.contentType))
/** PDF, Word and Excel lead the card with their file icon; the rest keep the glyph. */
const fileIcon = computed(() => fileIconOf(props.document.contentType))
const href = computed(() => contentUrl(props.document.id))

/**
 * Whether to attempt an inline render. Starts from the format and is turned off by a load failure, so a
 * document whose bytes are missing (the endpoint 404s for that case) falls back to the file card instead of
 * leaving a broken image.
 */
const imageFailed = ref(false)
const showImage = computed(() => isPreviewable(props.document.contentType) && !imageFailed.value)

// A different document in the same instance must not inherit the previous one's failure.
watch(() => props.document.id, () => { imageFailed.value = false })
</script>

<template>
  <!-- The image loads straight from the proxy URL — NO BLOB: the proxy adds the bearer server-side, so there is
       no fetch, no object URL and nothing to revoke. -->
  <div
    v-if="showImage"
    data-testid="document-preview-image"
    class="flex max-h-[26rem] items-center justify-center overflow-hidden border border-surface-200 bg-surface-50 dark:border-surface-700 dark:bg-surface-900"
  >
    <img
      :src="href"
      :alt="document.title"
      class="max-h-[26rem] w-auto object-contain"
      @error="imageFailed = true"
    >
  </div>

  <div
    v-else
    data-testid="document-preview-card"
    class="flex flex-col items-center gap-2 border border-surface-200 bg-surface-50 px-4 py-8 dark:border-surface-700 dark:bg-surface-900"
  >
    <img
      v-if="fileIcon"
      data-test="document-thumb-file"
      :src="fileIcon"
      alt=""
      class="size-12"
    >
    <UIcon v-else :name="format.icon" class="text-3xl" :class="format.tone" />
    <p class="max-w-full truncate text-[13px] font-medium text-surface-800 dark:text-surface-200">
      {{ document.originalFileName }}
    </p>
    <p class="text-2xs text-surface-400">
      {{ format.label }} · {{ formatBytes(document.sizeBytes) }}
    </p>
    <!-- Offered to any reader: this branch is the only way a non-previewable format reaches the caller at all. -->
    <a
      :href="href"
      :download="document.originalFileName"
      class="mt-1 inline-flex items-center gap-1.5 bg-primary px-3 py-1.5 text-xs font-medium text-inverted transition hover:bg-primary/90"
    >
      <UIcon name="i-lucide-download" class="text-2xs" />
      Download
    </a>
    <p class="text-2xs text-surface-400">
      {{ imageFailed ? 'This file could not be loaded.' : 'No preview for this format.' }}
    </p>
  </div>
</template>
