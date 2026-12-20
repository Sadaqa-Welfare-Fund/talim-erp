<script setup lang="ts">
/**
 * CatalogueQuickAddEmpty — goes in a `USelectMenu`'s `#empty` slot, inside a `CatalogueQuickAdd`. It replaces the
 * menu's own "No available options", so the message stays for everyone and the "Add" button is added for catalogue
 * managers. The dialog itself is the wrapper's: this lives in the popover, which unmounts when it closes.
 */
import { QUICK_ADD_KEY } from '~~/layers/catalogues/composables/quickAddContext'

withDefaults(defineProps<{ search?: string }>(), { search: '' })

const ctx = inject(QUICK_ADD_KEY)
if (!ctx) throw new Error('CatalogueQuickAddEmpty must sit inside a CatalogueQuickAdd')
</script>

<template>
  <div class="flex items-center justify-between gap-2 px-2 py-1.5 text-sm text-muted">
    <span>No {{ ctx!.label }} found</span>
    <UButton
      v-if="ctx!.canAdd.value"
      size="xs"
      variant="ghost"
      icon="i-lucide-plus"
      label="Add"
      @click="ctx!.add(search)"
    />
  </div>
</template>
