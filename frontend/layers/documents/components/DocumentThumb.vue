<script setup lang="ts">
/**
 * DocumentThumb — `FileThumb` for a STORED document: an image loads straight
 * from the proxy URL (the proxy adds the bearer, so no blob); PDF, Word and
 * Excel show their file icon; the rest keep the format glyph.
 */
import FileThumb, { type FileThumbSize } from './FileThumb.vue'
import { contentUrl } from '~~/layers/documents/constants/document-routes'

const props = defineProps<{
  document: { id: string, contentType: string }
  size?: FileThumbSize
}>()
</script>

<template>
  <FileThumb :content-type="props.document.contentType" :image-src="contentUrl(props.document.id)" :size="size" />
</template>
