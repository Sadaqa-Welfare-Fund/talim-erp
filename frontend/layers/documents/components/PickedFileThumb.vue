<script setup lang="ts">
/**
 * PickedFileThumb — `FileThumb` for a file picked on this device and not
 * uploaded yet. An image shows from a local object URL, created for this file
 * and released when the file changes or the thumb goes; the type comes from the
 * browser, else from the extension.
 */
import FileThumb, { type FileThumbSize } from './FileThumb.vue'
import { contentTypeOfPicked, isPreviewable } from '~~/layers/documents/constants/document-format'

const props = defineProps<{ file: File, size?: FileThumbSize }>()

const contentType = computed(() => contentTypeOfPicked(props.file))
const imageSrc = ref<string | null>(null)

function release() {
  if (imageSrc.value) URL.revokeObjectURL(imageSrc.value)
  imageSrc.value = null
}

watch(() => props.file, (file) => {
  release()
  if (isPreviewable(contentTypeOfPicked(file))) imageSrc.value = URL.createObjectURL(file)
}, { immediate: true })

onBeforeUnmount(release)
</script>

<template>
  <FileThumb :content-type="contentType" :image-src="imageSrc" :size="size" />
</template>
