<script setup lang="ts">
const navOpen = ref(false)
</script>

<template>
  <div class="flex h-screen overflow-hidden bg-surface-50 dark:bg-surface-900">
    <AppSidebar :open="navOpen" @close="navOpen = false" />
    <div class="flex min-w-0 flex-1 flex-col">
      <AppTopbar @toggle="navOpen = !navOpen" />
      <main class="flex-1 overflow-y-auto">
        <div class="mx-auto max-w-6xl px-5 py-7 sm:px-8">
          <slot />
        </div>
      </main>
      <!-- The page's main actions on a phone, under the thumb and over the home
           indicator. Pages fill it through AppActionBar; empty, it takes no room. -->
      <div
        id="app-action-bar"
        class="flex flex-none flex-col gap-2 border-t border-surface-200 bg-surface-0 px-3 pt-2.5 pb-[calc(0.625rem+env(safe-area-inset-bottom))] empty:hidden md:hidden dark:border-surface-700 dark:bg-surface-800"
      />
    </div>
  </div>
</template>
