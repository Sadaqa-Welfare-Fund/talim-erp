<script setup lang="ts">
/**
 * AppActionBar — a page's main actions, docked under the thumb on a phone.
 *
 * Below `md` the slot is teleported into the shell's bar (`#app-action-bar` in
 * AppShell), which stays put while the page scrolls and pads itself over the
 * home indicator. On a wider screen, or with no shell to dock into (a test
 * mounting the page alone), the slot renders where it stands. One instance
 * either way, so a ref or a focused field inside survives the move.
 *
 * The slot hears `docked` to size its buttons for the bar.
 *
 * `dock` names the shell's slot to dock into: the bottom bar by default, or
 * `app-topbar-actions` for the one action a phone's topbar carries (the "+").
 *
 * The dock is looked up once mounted, so the server render and the first client
 * render agree (inline), and the actions move into the bar after hydration.
 */
const props = withDefaults(defineProps<{ dock?: string }>(), { dock: 'app-action-bar' })

const phone = useMediaQuery('(max-width: 767.98px)')
const target = shallowRef<HTMLElement | null>(null)
onMounted(() => { target.value = document.getElementById(props.dock) })
const docked = computed(() => phone.value && !!target.value)
</script>

<template>
  <Teleport :to="target ?? 'body'" :disabled="!docked">
    <slot :docked="docked" />
  </Teleport>
</template>
