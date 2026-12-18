<script setup lang="ts">
const emit = defineEmits<{ toggle: [] }>()

const route = useRoute()
const colorMode = useColorMode()
const { displayName } = useMyAccess()

const title = computed(() => route.meta.title as string | undefined)
const subtitle = computed(() => route.meta.subtitle as string | undefined)

// Per-caller heading for pages with no fixed title of their own (`meta.title`
// unset, `meta.greeting: true` instead — see `dashboard/pages/index.vue`).
// `displayName` is `''` for a caller with no name yet, same fallback as a
// `null` one: just "Hello", no trailing comma.
const greeting = computed(() =>
  route.meta.greeting ? `Hello${displayName.value ? ', ' + displayName.value : ''}` : undefined,
)

// Detail/subroutes set `meta.parent` to expose a back affordance to their list.
// Navigating to the explicit parent (not history.back) stays reliable on a
// direct visit or refresh, where there is no history to go back to.
const parent = computed(() => route.meta.parent as { to: string, label?: string } | undefined)

function toggleTheme(): void {
  colorMode.preference = colorMode.value === 'dark' ? 'light' : 'dark'
}
</script>

<template>
  <header
    class="app-topbar flex h-16 flex-none items-center gap-4 border-b border-surface-200 bg-surface-0 px-5 dark:border-surface-800 dark:bg-surface-900"
  >
    <UButton
      icon="i-lucide-menu"
      variant="ghost"
      color="neutral"
      size="sm"
      class="lg:hidden"
      aria-label="Toggle navigation"
      @click="emit('toggle')"
    />

    <UButton
      v-if="parent"
      :to="parent.to"
      icon="i-lucide-arrow-left"
      variant="ghost"
      color="neutral"
      size="sm"
      class="flex-none"
      :aria-label="parent.label ? `Back to ${parent.label}` : 'Back'"
    />

    <div class="min-w-0 flex-1">
      <h1 v-if="greeting || title" class="truncate text-base font-semibold leading-tight text-surface-900 dark:text-surface-100">
        {{ greeting ?? title }}
      </h1>
      <p v-if="subtitle" class="truncate max-md:hidden text-xs font-light text-surface-500 dark:text-surface-400">
        {{ subtitle }}
      </p>
    </div>

    <!-- The page's one main action on a phone (the list's "+"), docked here by
         AppActionBar with `dock="app-topbar-actions"`. Empty, it takes no room. -->
    <div id="app-topbar-actions" class="flex items-center empty:hidden md:hidden" />

    <!-- Search, theme then notifications, 4px apart, each a bare 28px ghost
         square with a 16px icon — sadaqa's top-bar cluster, so both products'
         chrome reads the same (search widens for its label and ⌘K from md up).
         Search renders itself only for SRM readers, the bell only for callers
         holding `notifications.access`. -->
    <div class="flex items-center gap-1">
      <SearchButton />
      <ClientOnly>
        <UButton
          variant="ghost"
          color="neutral"
          size="sm"
          class="size-7 p-1.5 border-0"
          :aria-label="colorMode.value === 'dark' ? 'Switch to light mode' : 'Switch to dark mode'"
          @click="toggleTheme"
        >
          <UIcon :name="colorMode.value === 'dark' ? 'i-lucide-sun' : 'i-lucide-moon'" class="size-4" />
        </UButton>
        <template #fallback>
          <UButton variant="ghost" color="neutral" size="sm" class="size-7 p-1.5 border-0" disabled aria-label="Toggle colour mode">
            <UIcon name="i-lucide-moon" class="size-4" />
          </UButton>
        </template>
      </ClientOnly>
      <NotificationBell />
    </div>
  </header>
</template>
