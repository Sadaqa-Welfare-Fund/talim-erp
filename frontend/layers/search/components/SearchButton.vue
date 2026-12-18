<script setup lang="ts">
/**
 * SearchButton — the topbar's way into the ⌘K palette, and the owner of its
 * global shortcut (⌘K on a Mac, Ctrl+K elsewhere; it works from inside a field
 * too, which is where a reader usually is when they want to jump). Only
 * `meta_k` is registered: Nuxt UI already maps `meta` to Ctrl off macOS, and a
 * `ctrl_k` would fire twice there and steal Ctrl+K (kill-line) on a Mac.
 *
 * ABSENT, NOT DISABLED, for a caller without `srm.access` or without read on
 * any searchable type: the palette would only ever answer "nothing". The
 * shortcut checks the same gate, since it is registered either way.
 */
import { useCanSearch } from '../composables/useCanSearch'

const visible = useCanSearch()

const open = ref(false)

function show(): void {
  if (visible.value) open.value = true
}

defineShortcuts({
  meta_k: { usingInput: true, handler: show },
})
</script>

<template>
  <template v-if="visible">
    <!-- The theme toggle's ghost idiom, widened for its label from md up; a bare 28px square on a phone. -->
    <UButton
      variant="ghost"
      color="neutral"
      size="sm"
      class="h-7 gap-1.5 border-0 px-1.5"
      aria-label="Search everything"
      aria-keyshortcuts="Meta+K"
      @click="show"
    >
      <UIcon name="i-lucide-search" class="size-4" />
      <span class="text-body max-md:hidden">Search</span>
      <span class="flex items-center gap-0.5 max-md:hidden" aria-hidden="true"><UKbd value="meta" /><UKbd value="k" /></span>
    </UButton>
    <SearchPalette v-model:open="open" />
  </template>
</template>
