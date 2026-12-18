<script setup lang="ts">
interface Props {
  /** Section label shown in small caps at the top (e.g. "Personal", "Banking") */
  label?: string
  /** Optional Iconify name rendered before the label (e.g. "i-lucide-user") */
  icon?: string
  /** Padding variant */
  padding?: 'none' | 'sm' | 'md' | 'lg'
  /** Render as a seamless wrapper (filter bar + table use their own padding) */
  flush?: boolean
}

const props = withDefaults(defineProps<Props>(), {
  label: undefined,
  icon: undefined,
  padding: 'md',
  flush: false,
})

const paddingClass = computed(() => {
  if (props.flush) return ''
  const map = {
    none: '',
    sm: 'p-4',
    md: 'p-5',
    lg: 'p-6',
  }
  return map[props.padding]
})
</script>

<template>
  <div
    class="border border-surface-200 bg-surface-0 dark:border-surface-700 dark:bg-surface-800"
    :class="[paddingClass, flush ? 'overflow-hidden' : '']"
  >
    <h3
      v-if="label"
      class="mb-4 flex items-center gap-2 text-2xs font-semibold uppercase tracking-widest text-surface-400"
    >
      <UIcon v-if="icon" :name="icon" class="text-sm text-primary-500 dark:text-primary-400" />
      {{ label }}
    </h3>
    <slot />
  </div>
</template>
