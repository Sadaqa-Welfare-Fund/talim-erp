<script setup lang="ts">
/**
 * AppDisabledReason — a tooltip that explains why the control in its slot is
 * disabled (e.g. the tasks panels' "Create Task" while the owner is archived).
 *
 * A disabled <button> receives no pointer or focus events, so a UTooltip on the
 * button itself never opens. The tooltip's trigger is this wrapper instead,
 * which becomes a tab stop while there is a reason, so keyboard users reach it
 * too; the reason is also sr-only text the wrapper is described by, since the
 * tooltip only exists while it is open. With no reason it is a plain,
 * untabbable wrapper and the slot behaves as if unwrapped.
 */
const props = withDefaults(defineProps<{ reason?: string | null }>(), { reason: null })

const reasonId = useId()
</script>

<template>
  <UTooltip :text="props.reason ?? undefined" :content="{ side: 'top' }">
    <span
      class="inline-flex"
      :tabindex="props.reason ? 0 : undefined"
      :aria-describedby="props.reason ? reasonId : undefined"
      data-test="disabled-reason-trigger"
    >
      <slot />
      <span v-if="props.reason" :id="reasonId" class="sr-only">{{ props.reason }}</span>
    </span>
  </UTooltip>
</template>
