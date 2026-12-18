<script setup lang="ts">
/**
 * /notifications/preferences — which channels may notify this caller.
 *
 * OPT-OUT: no stored record means enabled, and the endpoint always reports
 * every channel. So the response is authoritative and there is no "unset" state
 * to render — the page maps what it receives rather than composing the list
 * from a local enumeration, which means a channel the backend stops reporting
 * stops being offered with no release here.
 *
 * READ NEEDS ACCESS, WRITING NEEDS MANAGE. A caller's own settings are their
 * own information: refusing to display them would hide the state governing
 * their inbox from the person whose inbox it is. So the guard admits anyone
 * with `notifications.access` and the CONTROLS answer to
 * `notifications:preferences.manage`.
 *
 * THIS PAGE GOVERNS DELIVERY, NOT HISTORY. Disabling the in-app channel stops
 * future pushes; it does not empty the inbox. "Do not notify me" and "hide what
 * I was notified about" are different requests and only the first is on offer —
 * a caller who believes otherwise thinks they are destroying a record.
 */
import type { NotificationChannel } from '../../types/notification'
import { useNotificationsStore } from '../../stores/useNotificationsStore'
import {
  NOTIFICATIONS_ACCESS,
  NOTIFICATIONS_PREFERENCES_MANAGE,
} from '../../constants/notification-permissions'

definePageMeta({
  title: 'Notification preferences',
  subtitle: 'Which channels may reach you',
  layout: 'dashboard',
  middleware: () => {
    const { hasPermission } = useMyAccess()
    if (!hasPermission(NOTIFICATIONS_ACCESS)) return navigateTo('/')
  },
})

const store = useNotificationsStore()
const { hasPermission } = useMyAccess()
const canManage = computed(() => hasPermission(NOTIFICATIONS_PREFERENCES_MANAGE))

onMounted(() => store.fetchPreferences())

/**
 * `Sms` is reported by the backend and NOT DELIVERED ON.
 *
 * Rendered disabled with the reason, not hidden. Three options and only one is
 * honest: hidden makes a caller who has heard SMS is coming hunt the page and
 * conclude it is broken; enabled promises delivery that never happens; disabled
 * with a reason says the true thing, which is that the channel exists and does
 * not work yet.
 */
const UNSUPPORTED: NotificationChannel[] = ['Sms']

const LABELS: Record<NotificationChannel, string> = {
  Email: 'Email',
  Sms: 'SMS',
  InApp: 'In-app',
}

const HINTS: Record<NotificationChannel, string> = {
  Email: 'Sent to your account address.',
  Sms: 'Not available yet.',
  InApp: 'Shown in the bell and the inbox.',
}

function isSupported(channel: NotificationChannel): boolean {
  return !UNSUPPORTED.includes(channel)
}
</script>

<template>
  <section class="max-w-2xl space-y-4">
    <div v-if="store.preferencesLoading && !store.preferences.length" class="flex justify-center py-16">
      <UIcon name="i-lucide-loader-circle" class="text-2xl text-surface-400 animate-spin" />
    </div>

    <AppCard v-else padding="md">
      <ul class="divide-y divide-surface-100 dark:divide-surface-700">
        <li
          v-for="pref in store.preferences"
          :key="pref.channel"
          class="flex items-center justify-between gap-4 py-3 first:pt-0 last:pb-0"
        >
          <div>
            <p class="text-[13px] font-medium text-surface-800 dark:text-surface-200">
              {{ LABELS[pref.channel] ?? pref.channel }}
            </p>
            <p class="mt-0.5 text-2xs text-surface-400">
              {{ HINTS[pref.channel] ?? '' }}
            </p>
          </div>

          <USwitch
            :model-value="pref.isEnabled"
            :disabled="!canManage || !isSupported(pref.channel)"
            :aria-label="`${LABELS[pref.channel] ?? pref.channel} notifications`"
            @update:model-value="store.setPreference(pref.channel, $event)"
          />
        </li>
      </ul>

      <p class="mt-4 border-t border-surface-100 pt-3 text-2xs text-surface-400 dark:border-surface-700">
        These settings govern future delivery. Turning a channel off does not
        remove anything already in your inbox.
      </p>

      <p v-if="!canManage" class="mt-1 text-2xs text-surface-400">
        You can see your settings but not change them.
      </p>
    </AppCard>
  </section>
</template>
