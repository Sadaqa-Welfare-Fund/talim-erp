<script setup lang="ts">
/**
 * SystemSettingsTabs — the strip shared by every System Settings surface.
 *
 * ROUTES, NOT LOCAL STATE. Each tab is a `NuxtLink`, so a catalogue keeps its
 * address, the back button behaves, and a reload lands where the caller was.
 * Tab state held in a `ref` would lose all three.
 *
 * ONLY THE TABS THIS CALLER MAY SEE, from `useSystemSettingsTabs`. Roles and
 * catalogues answer to different permissions and neither implies the other, so
 * the strip is built per caller rather than rendered whole and gated with
 * `disabled` — a visible tab that refuses to open is worse than one that was
 * never offered.
 *
 * NOT a tabs component (UTabs). That owns selection as internal state and
 * wants panels as children; here the "panel" is a routed page and the selection
 * is the URL. Borrowing it would mean fighting it on both.
 */
const { tabs } = useSystemSettingsTabs()
const route = useRoute()

function isActive(to: string): boolean {
  return route.path.startsWith(to)
}
</script>

<template>
  <!-- Hidden when a caller has only one tab: a strip of one names the page
       twice and offers nothing to switch to. -->
  <nav
    v-if="tabs.length > 1"
    class="mb-5 flex items-center gap-1 border-b border-surface-200 dark:border-surface-700"
  >
    <NuxtLink
      v-for="tab in tabs"
      :key="tab.key"
      :to="tab.to"
      class="relative px-3 py-2 text-[13px] transition"
      :class="isActive(tab.to)
        ? 'font-semibold text-primary-600 dark:text-primary-400'
        : 'text-surface-500 hover:text-surface-800 dark:text-surface-400 dark:hover:text-surface-200'"
    >
      {{ tab.label }}
      <span
        v-if="isActive(tab.to)"
        class="absolute inset-x-2 -bottom-px h-0.5 rounded-t bg-primary-500"
      />
    </NuxtLink>
  </nav>
</template>
