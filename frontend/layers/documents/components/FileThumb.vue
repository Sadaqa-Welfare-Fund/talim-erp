<script setup lang="ts">
/**
 * FileThumb — the mark for a file anywhere documents or notes show one.
 *
 * Three answers, in order:
 *   1. an IMAGE shows itself, from `imageSrc` (the proxy URL for a stored
 *      document, a local object URL for a picked file);
 *   2. PDF, Word and Excel show their FILE ICON (`public/file-icons/`), the mark
 *      people already know those files by;
 *   3. anything else (CSV) keeps the format glyph in its tone.
 *
 * A broken image falls back to the glyph rather than leaving a hole.
 *
 * SIZES. `xs` is a 16px mark inside a line of text (a note's attachment chip),
 * with no tile. `md` is a 32px tile for a compact row (the note form's
 * attachments). `sm` is the 40px tile a list row leads with. `fill` takes its
 * container's box, for a picker tile that sizes itself.
 *
 * Decorative (`aria-hidden`): every caller prints the document's title beside it.
 */
import { fileIconOf, formatOf, isPreviewable } from '~~/layers/documents/constants/document-format'

export type FileThumbSize = 'xs' | 'md' | 'sm' | 'fill'

const props = withDefaults(defineProps<{
  contentType: string
  imageSrc?: string | null
  size?: FileThumbSize
}>(), { imageSrc: null, size: 'sm' })

const failed = ref(false)
watch(() => props.imageSrc, () => { failed.value = false })

const showImage = computed(() => isPreviewable(props.contentType) && !!props.imageSrc && !failed.value)
const fileIcon = computed(() => fileIconOf(props.contentType))
const format = computed(() => formatOf(props.contentType))

const BOX: Record<FileThumbSize, string> = {
  xs: 'size-4',
  md: 'size-8 bg-surface-100 dark:bg-surface-700',
  sm: 'size-10 bg-surface-100 dark:bg-surface-700',
  fill: 'h-full w-full',
}
const ICON: Record<FileThumbSize, string> = { xs: 'size-4', md: 'size-6', sm: 'size-7', fill: 'size-9' }
const GLYPH: Record<FileThumbSize, string> = { xs: 'text-xs', md: 'text-base', sm: 'text-lg', fill: 'text-2xl' }
</script>

<template>
  <span
    data-test="document-thumb"
    class="flex shrink-0 items-center justify-center overflow-hidden"
    :class="BOX[size]"
    aria-hidden="true"
  >
    <img
      v-if="showImage"
      data-test="document-thumb-image"
      :src="imageSrc!"
      alt=""
      class="h-full w-full object-cover"
      loading="lazy"
      @error="failed = true"
    >
    <img
      v-else-if="fileIcon"
      data-test="document-thumb-file"
      :src="fileIcon"
      alt=""
      :class="ICON[size]"
    >
    <UIcon v-else :name="format.icon" :class="[GLYPH[size], format.tone]" />
  </span>
</template>
