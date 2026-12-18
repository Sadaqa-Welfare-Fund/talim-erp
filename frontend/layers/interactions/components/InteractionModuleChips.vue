<script setup lang="ts">
/**
 * The module filter as chips in the bar: "All", then one per module, each with
 * the module's colour — the same hue the feed's markers wear, so the control is
 * its own legend. One tap adds a module, a second removes it, "All" clears.
 *
 * FIVE MODULES, NOT SEVEN. Notes and Documents are in the backend's vocabulary
 * but keep no activity log, so picking either always returned an empty feed.
 * They come back here when their logs land.
 *
 * A phone scrolls the row sideways; the chips keep their width.
 */
import { INTERACTION_ENTITY_META } from '../constants/interaction-entity'
import type { InteractionEntityType } from '../types/interaction'

const selected = defineModel<InteractionEntityType[]>({ required: true })

const emit = defineEmits<{ change: [] }>()

const MODULES: InteractionEntityType[] = ['Partners', 'Contacts', 'Campaigns', 'Projects', 'Tasks']

const options = MODULES.map((type) => ({ type, dot: INTERACTION_ENTITY_META[type].dot }))

function toggle(type: InteractionEntityType) {
  selected.value = selected.value.includes(type)
    ? selected.value.filter((t) => t !== type)
    : [...selected.value, type]
  emit('change')
}

function clear() {
  if (!selected.value.length) return
  selected.value = []
  emit('change')
}

const chip = 'inline-flex h-11 shrink-0 items-center gap-2 border px-3.5 text-[15px] font-medium md:h-9 md:px-3 md:text-sm'
const on = 'relative z-10 border-primary-800 bg-primary-800 text-white dark:border-primary-300 dark:bg-primary-300 dark:text-surface-900'
const off = 'border-surface-300 bg-white text-surface-700 hover:bg-surface-50 dark:border-surface-600 dark:bg-surface-800 dark:text-surface-200'
</script>

<template>
  <div role="group" aria-label="Module" class="flex gap-1.5 md:gap-0 md:[&>*+*]:-ml-px">
    <button
      type="button"
      :aria-pressed="!selected.length"
      :class="[chip, selected.length ? off : on]"
      @click="clear"
    >
      All
    </button>
    <button
      v-for="o in options"
      :key="o.type"
      type="button"
      :aria-pressed="selected.includes(o.type)"
      :class="[chip, selected.includes(o.type) ? on : off]"
      @click="toggle(o.type)"
    >
      <span class="size-2 shrink-0" :class="selected.includes(o.type) ? 'bg-current' : o.dot" aria-hidden="true" />
      {{ o.type }}
    </button>
  </div>
</template>
