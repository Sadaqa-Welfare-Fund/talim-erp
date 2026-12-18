<script setup lang="ts">
interface Props {
  search?: string
  searchPlaceholder?: string
  hasActiveFilters?: boolean
  /** The search field's size. A phone takes `xl`, a thumb-sized row the slot's buttons stretch to. */
  searchSize?: 'sm' | 'xl'
}

const props = withDefaults(defineProps<Props>(), {
  searchPlaceholder: 'Search…',
  hasActiveFilters: false,
  searchSize: 'sm',
})

const emit = defineEmits<{
  'update:search': [value: string]
  reset: []
}>()

const localSearch = computed({
  get: () => props.search ?? '',
  set: (v: string) => emit('update:search', v),
})
</script>

<template>
  <div class="flex flex-wrap items-center gap-2 px-4 py-3 border-b border-surface-100 dark:border-surface-700">
    <UInput
      v-model="localSearch"
      :placeholder="searchPlaceholder"
      icon="i-lucide-search"
      class="flex-1 max-w-xs"
      :size="searchSize"
    />
    <slot />
    <UButton
      v-if="hasActiveFilters"
      icon="i-lucide-funnel-x"
      color="neutral"
      variant="ghost"
      square
      aria-label="Reset Filters"
      @click="emit('reset')"
    />
  </div>
</template>
