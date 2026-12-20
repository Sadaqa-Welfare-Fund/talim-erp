<script setup lang="ts">
/**
 * AppMultiSelectValue — the closed-trigger text of a multiple USelectMenu that
 * collapses to a count past `maxLabels`, as PrimeVue's MultiSelect
 * `max-selected-labels` did (see `multiSelectLabel`). Rendered inside the
 * menu's `#default` slot and styled with the slot's own `ui` classes, so the
 * value and placeholder colours stay the select theme's:
 *
 *   <template #default="{ modelValue, ui }">
 *     <AppMultiSelectValue :model-value="modelValue" :items="items" :max-labels="2" placeholder="Type" :ui="ui" />
 *   </template>
 *
 * The slot does not pass the menu's placeholder through, so it is a prop here.
 */
import { multiSelectLabel } from '~~/layers/shared/utils/multi-select-label'

const props = withDefaults(defineProps<{
  modelValue?: unknown
  items: readonly object[]
  maxLabels: number
  placeholder: string
  ui: { value(): string, placeholder(): string }
  countLabel?: string
  labelKey?: string
  valueKey?: string
}>(), {
  modelValue: undefined,
  countLabel: undefined,
  labelKey: undefined,
  valueKey: undefined,
})

const label = computed(() => multiSelectLabel(
  Array.isArray(props.modelValue) ? props.modelValue : [],
  props.items,
  { maxLabels: props.maxLabels, countLabel: props.countLabel, labelKey: props.labelKey, valueKey: props.valueKey },
))
</script>

<template>
  <span v-if="label" data-slot="value" :class="ui.value()">{{ label }}</span>
  <span v-else data-slot="placeholder" :class="ui.placeholder()">{{ placeholder }}</span>
</template>
