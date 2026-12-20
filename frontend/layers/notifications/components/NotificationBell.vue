<script setup lang="ts">
/**
 * NotificationBell — the unread count in the topbar, and the way into the
 * dropdown.
 *
 * THE BADGE IS THE SERVER'S NUMBER. `unreadCount` arrives on every inbox read
 * and is never derived from the loaded rows. The two answer different
 * questions: the rows are one page, the count is global. A bell that counts its
 * page shows "5" to somebody holding forty, and the number SHRINKS as they page
 * forward — which is the opposite of what a badge is for. The previous
 * implementation of this feature counted, and a sibling layout shipped a
 * literal `badge="3"` that rendered three for every user forever.
 *
 * NOTHING AT ZERO. A badge reading "0" is a notification announcing the absence
 * of notifications.
 *
 * NOT RENDERED WITHOUT `notifications.access` — absent, not disabled. A
 * disabled bell advertises a feature the caller cannot reach and invites a
 * support ticket; the permission arrives in the session-cached grant list, so
 * deciding this costs no request.
 *
 * The button matches the theme toggle beside it rather than introducing a
 * second control idiom into the same corner.
 */
import { useNotificationsStore } from '../stores/useNotificationsStore'
import { useNotificationsPoll } from '../composables/useNotificationsPoll'
import { NOTIFICATIONS_ACCESS } from '../constants/notification-permissions'

const { hasPermission } = useMyAccess()
const canSee = computed(() => hasPermission(NOTIFICATIONS_ACCESS))

const store = useNotificationsStore()
const open = ref(false)

// The gate is PASSED IN, not implied by the `v-if` below. Setup runs whether
// or not the template renders, so without this a caller lacking the permission
// showed no bell and still polled the inbox every minute — every request
// answering 403. A test caught it; the `v-if` alone never would have.
useNotificationsPoll(() => canSee.value)

/** Capped for width — a badge is a signal, not a figure to read precisely. */
const badge = computed(() => (store.unreadCount > 99 ? '99+' : String(store.unreadCount)))
</script>

<template>
  <div v-if="canSee" class="relative">
    <UPopover v-model:open="open">
      <UButton
        variant="ghost"
        color="neutral"
        size="sm"
        class="size-7 p-1.5 border-0"
        :aria-label="store.unreadCount ? `Notifications, ${store.unreadCount} unread` : 'Notifications'"
      >
        <UIcon name="i-lucide-bell" class="size-4" />
      </UButton>

      <template #content>
        <NotificationDropdown @opened="open = false" />
      </template>
    </UPopover>

    <!-- Absent at zero, not rendered empty: see the note above. -->
    <span
      v-if="store.unreadCount > 0"
      class="pointer-events-none absolute -right-1 -top-1 grid min-w-[1.15rem] place-items-center bg-red-600 px-1 text-[10px] font-semibold leading-4 text-white"
    >
      {{ badge }}
    </span>
  </div>
</template>
