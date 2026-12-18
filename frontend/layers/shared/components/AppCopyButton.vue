<script setup lang="ts">
/**
 * A discreet copy-to-clipboard icon button for one value — an email, a phone, a
 * URL. `label` names the value ("email") and becomes both the accessible name
 * ("Copy email") and the confirmation ("Email copied").
 *
 * The icon turns into a check for a moment after a copy, so the act confirms
 * itself where the eye already is; the toast says the same for whoever looked
 * away, or cannot see the icon.
 */
const props = defineProps<{
  value: string
  label: string
  /**
   * Hide on desktop until the nearest `group` ancestor is hovered or the button
   * is focused, so a list of facts does not carry an icon on every line at rest.
   * ALWAYS SHOWN BELOW `md`: a phone has no hover, and copying is the common
   * act there. The caller marks the line `group`.
   */
  hoverReveal?: boolean
}>()

const toast = useAppToast()
const copied = ref(false)
let timer: ReturnType<typeof setTimeout> | undefined

const done = computed(() => `${props.label.charAt(0).toUpperCase()}${props.label.slice(1)} copied`)

async function copy() {
  try {
    await navigator.clipboard.writeText(props.value)
    toast.success(done.value, props.value)
    copied.value = true
    clearTimeout(timer)
    timer = setTimeout(() => (copied.value = false), 1500)
  }
  catch {
    toast.error(`Couldn't copy ${props.label}`, 'The browser refused clipboard access')
  }
}

onBeforeUnmount(() => clearTimeout(timer))
</script>

<template>
  <UButton
    size="xs"
    color="neutral"
    variant="ghost"
    :icon="copied ? 'i-lucide-check' : 'i-lucide-copy'"
    :aria-label="copied ? done : `Copy ${label}`"
    :class="hoverReveal && 'md:opacity-0 md:group-hover:opacity-100 md:focus-visible:opacity-100'"
    @click="copy"
  />
</template>
