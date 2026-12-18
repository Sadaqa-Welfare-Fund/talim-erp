<script setup lang="ts">
import type { DropdownMenuItem } from '@nuxt/ui'

// `collapsed` reflects the desktop icon-only sidebar. Text/chevron are hidden
// only at `lg` so the mobile offcanvas still shows the full account row.
defineProps<{ collapsed?: boolean }>()

const { user, logout } = useAuth()

const label = computed(
  () => user.value?.name ?? user.value?.preferredUsername ?? user.value?.email ?? 'Account',
)
const initials = computed(
  () =>
    label.value
      .split(' ')
      .map((w) => w[0])
      .slice(0, 2)
      .join('')
      .toUpperCase() || 'U',
)
// Two groups: the account the menu belongs to, then the way out — the divider
// between them is the group boundary.
const items = computed<DropdownMenuItem[][]>(() => [
  [{ label: user.value?.email ?? '', icon: 'i-lucide-user' }],
  [{ label: 'Sign out', icon: 'i-lucide-log-out', onSelect: () => void logout() }],
])
</script>

<template>
  <div>
    <UDropdownMenu :items="items" :content="{ side: 'top', align: 'start' }">
      <button
        type="button"
        class="flex w-full items-center gap-3 px-2.5 py-2 text-left transition hover:bg-surface-100 dark:hover:bg-surface-700"
        :class="collapsed ? 'lg:justify-center lg:px-0' : ''"
        :title="collapsed ? label : undefined"
      >
        <span
          class="grid h-9 w-9 flex-none place-items-center rounded-full ledger-round bg-primary text-xs font-semibold text-inverted"
        >
          {{ initials }}
        </span>
        <span class="flex min-w-0 flex-col leading-tight" :class="collapsed ? 'lg:hidden' : ''">
          <span class="truncate text-[13px] font-semibold text-surface-900 dark:text-surface-100">{{
            label
          }}</span>
          <span class="truncate text-2xs text-surface-500 dark:text-surface-400">{{
            user?.email
          }}</span>
        </span>
        <UIcon name="i-lucide-chevron-down" class="ml-auto flex-none text-surface-400" :class="collapsed ? 'lg:hidden' : ''" />
      </button>
    </UDropdownMenu>
  </div>
</template>
