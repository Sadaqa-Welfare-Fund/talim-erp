<script setup lang="ts">
/**
 * /notifications — the full inbox.
 *
 * READ AND UNREAD ALIKE, unlike the dropdown. The bell answers "what needs my
 * attention"; this answers "what was I told", and a record that hides what you
 * have already seen is not a record.
 *
 * ABSOLUTE TIMESTAMPS HERE. "2h ago" is right in an overlay glanced at between
 * tasks and wrong on the page somebody opens to find out when a thing actually
 * happened.
 */
import AppFailedState from '~~/layers/shared/components/AppFailedState.vue'
import type { NotificationItem } from '../../types/notification'
import { useNotificationsStore, INBOX_PAGE_SIZE } from '../../stores/useNotificationsStore'
import { NOTIFICATIONS_ACCESS } from '../../constants/notification-permissions'

definePageMeta({
  title: 'Notifications',
  subtitle: 'Everything you have been told',
  layout: 'dashboard',
  middleware: () => {
    const { hasPermission } = useMyAccess()
    if (!hasPermission(NOTIFICATIONS_ACCESS)) return navigateTo('/')
  },
})

const store = useNotificationsStore()
const { formatDateTime } = useAppFormatters()

onMounted(() => store.fetchInbox(1))

async function activate(item: NotificationItem) {
  await store.markRead(item.id)
  if (item.actionUrl) await navigateTo(item.actionUrl)
}
</script>

<template>
  <section class="space-y-4">
    <div class="flex items-center justify-end">
      <UButton
        v-if="store.unreadCount > 0"
        color="neutral"
        variant="outline"
        label="Mark All as Read"
        icon="i-lucide-check"
        @click="store.markAllRead()"
      />
    </div>

    <div v-if="store.loading && !store.items.length" class="flex justify-center py-16">
      <UIcon name="i-lucide-loader-circle" class="text-2xl text-surface-400 animate-spin" />
    </div>

    <!-- A failed read keeps whatever was already on screen and offers the
         retry, rather than replacing a readable list with an error. -->
    <AppFailedState
      v-else-if="store.error && !store.items.length"
      title="Notifications could not be loaded"
      :retrying="store.loading"
      @retry="store.fetchInbox(store.pageNumber)"
    />

    <AppEmptyState
      v-else-if="!store.items.length"
      icon="i-lucide-bell"
      title="No notifications"
      subtitle="You will be told here when something needs your attention."
    />

    <template v-else>
      <AppCard flush>
        <ul class="divide-y divide-surface-100 dark:divide-surface-700">
          <li v-for="item in store.items" :key="item.id">
            <button
              type="button"
              class="w-full px-5 py-4 text-left transition hover:bg-surface-50 dark:hover:bg-surface-700/40"
              @click="activate(item)"
            >
              <div class="flex items-baseline justify-between gap-4">
                <span
                  class="text-[13px] text-surface-800 dark:text-surface-200"
                  :class="item.readAt ? 'font-normal' : 'font-semibold'"
                >
                  <!-- An unread marker, not a severity chip. There is no
                       severity on this contract — see `NotificationItem`. -->
                  <span
                    v-if="!item.readAt"
                    class="mr-2 inline-block h-1.5 w-1.5 rounded-full ledger-round bg-primary-500 align-middle"
                  />
                  {{ item.subject }}
                </span>
                <span class="shrink-0 text-2xs tabular-nums text-surface-400">
                  {{ formatDateTime(item.createdOnUtc) }}
                </span>
              </div>
              <!-- Interpolated, never v-html. See `NotificationItem.body`. -->
              <p class="mt-1 text-xs leading-relaxed text-surface-500 dark:text-surface-400">
                {{ item.body }}
              </p>
            </button>
          </li>
        </ul>
      </AppCard>

      <!-- `$event.page` is ZERO-based (PrimeVue's), the API is one-based. The
           same +1 every other panel in this app applies. -->
      <AppPaginator
        :rows="INBOX_PAGE_SIZE"
        :total-records="store.totalCount"
        :page-number="store.pageNumber"
        @page="store.fetchInbox($event.page + 1)"
      />
    </template>
  </section>
</template>
