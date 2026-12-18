<script setup lang="ts">
/**
 * NotificationDropdown, the bell's peek at what is new.
 *
 * A PEEK, NOT A SECOND INBOX. The latest five, read and unread alike, no
 * paging. The moment it grows a page control it has become the inbox, and the
 * inbox page has become redundant, so the way to see more is the link at the
 * foot.
 *
 * READ AND UNREAD, NOT UNREAD-ONLY. It used to ask for unread rows exclusively
 * and empty out the moment the reader cleared their last one — "all caught up"
 * shown to someone who has been getting notifications for months. A dropdown
 * that only ever shows what's outstanding cannot also show what just happened;
 * showing the latest five regardless of read state can do both, with read rows
 * visually muted rather than dropped.
 *
 * READS ITS OWN LIST, not the inbox page's. The two ask different questions of
 * the same endpoint, the latest five versus everything at twenty, and while
 * they shared an array, opening this dropdown replaced whatever the inbox page
 * was showing.
 *
 * THE HIERARCHY IS INVERTED ON PURPOSE, and this is the whole design.
 * `subject` reads "A task was assigned to you" and `body` reads 'You have been
 * assigned the task "Task V6"'. The subject is the CATEGORY and the body is the
 * CONTENT. Rendering only the subject, which this did, produced five identical
 * lines distinguishable solely by their timestamps. So the subject becomes the
 * eyebrow and the body becomes the readable line.
 *
 * That mapping is what the legacy alerts widget's category chip does, without
 * inventing the field it used. That widget is fed by a different domain
 * (`DbAlert`, carrying `category`, `severity` and a partner) and none of the
 * three exists on this contract. Deriving a severity from prose would be
 * guesswork, and a client that declares a field the API never sends renders its
 * fallback branch forever, which is exactly what the reference implementation
 * of this feature does today.
 *
 * TWO ACTIONS, NOT ONE. Opening the record and clearing the row are different
 * intents, and the row used to conflate them: every click navigated away. A
 * reader who wants the notification gone without leaving the screen they are
 * working on now has that, and it is the one thing worth taking wholesale from
 * the legacy widget's row.
 *
 * RELATIVE TIMES HERE, ABSOLUTE ON THE PAGE. A dropdown answers "what just
 * happened"; a page answers "when did this happen".
 */
import type { NotificationItem } from '../types/notification'
import { useNotificationsStore } from '../stores/useNotificationsStore'

const emit = defineEmits<{ opened: [] }>()

const store = useNotificationsStore()
const { timeAgo } = useAppFormatters()

/** Opens the record the notification points at, and clears it on the way. */
async function open(item: NotificationItem) {
  emit('opened')
  // NOT AWAITED, and that is the point. `markRead` applies its optimistic
  // update synchronously, so the row is gone and the count has dropped before
  // it yields. Awaiting it only put a network round trip between the click and
  // the route change, which on a slow connection is the whole perceived cost of
  // opening a notification. Nothing here branches on its result.
  //
  // Its rollback is unaffected: it lives in the store, which outlives this
  // component, so a failure still restores the count and rebuilds the bell from
  // the server wherever the reader has landed. The request itself survives too,
  // because the navigation below is the router, not a document load.
  void store.markRead(item.id)
  // Internal path, so the router, never `window.open` or an anchor with a
  // target. A notification without one still marks read and leads nowhere.
  if (item.actionUrl) await navigateTo(item.actionUrl)
}

/**
 * Clears the row without leaving the page. The dropdown lists read and unread
 * alike, so the row stays put and simply restyles as read — it never
 * disappears from here.
 */
async function clear(item: NotificationItem) {
  await store.markRead(item.id)
}
</script>

<template>
  <div class="w-96">
    <!-- The count sits in the header as well as on the bell. The bell is
         covered by this panel while it is open, and "4" beside the title is
         how a reader knows how many of the rows below are unread, now that the
         rows themselves are read and unread mixed together. -->
    <div class="flex items-center justify-between gap-3 border-b border-surface-100 px-3 pb-2 dark:border-surface-700">
      <div class="flex items-center gap-2">
        <span class="text-2xs font-semibold uppercase tracking-widest text-surface-400">
          Notifications
        </span>
        <span
          v-if="store.unreadCount > 0"
          class="bg-red-600 px-1.5 text-[10px] font-semibold leading-4 text-white"
        >
          {{ store.unreadCount }}
        </span>
      </div>
      <button
        v-if="store.unreadCount > 0"
        type="button"
        class="text-2xs text-primary-600 hover:underline dark:text-primary-400"
        @click="store.markAllRead()"
      >
        Mark All as Read
      </button>
    </div>

    <div v-if="store.unreadLoading && !store.dropdownItems.length" class="flex justify-center py-8">
      <UIcon name="i-lucide-loader-circle" class="text-surface-400 animate-spin" />
    </div>

    <!-- "No notifications yet", not "You're all caught up": the dropdown now
         shows the latest five regardless of read state, so an empty list means
         this caller has never received one — not that they read their last row.
         Gated on `dropdownTotal`, the ever-received count from the server, not
         on `dropdownItems.length`: a caller with five read notifications and
         none unread still has rows to show here. -->
    <AppEmptyState
      v-else-if="!store.dropdownTotal"
      compact
      icon="i-lucide-bell"
      title="No notifications yet"
      subtitle="You'll see updates here."
    />

    <ul v-else class="divide-y divide-surface-100 py-1 dark:divide-surface-700">
      <li
        v-for="item in store.dropdownItems"
        :key="item.id"
        class="group relative px-3 py-2.5 transition hover:bg-surface-100 dark:hover:bg-surface-700"
      >
        <button type="button" class="flex w-full items-start gap-2 text-left" @click="open(item)">
          <!-- The unread indicator. Present only on unread rows, so its mere
               presence in the list is the read/unread signal — no separate
               legend needed. Sized and placed to sit on the eyebrow's baseline
               rather than float free of the text it marks. -->
          <span
            v-if="!item.readAt"
            class="mt-1.5 h-1.5 w-1.5 shrink-0 rounded-full ledger-round bg-primary-500"
            aria-hidden="true"
          />
          <span v-else class="mt-1.5 h-1.5 w-1.5 shrink-0" aria-hidden="true" />
          <span class="min-w-0 flex-1">
            <span class="flex items-baseline justify-between gap-3">
              <!-- The category, in the app's own eyebrow idiom. Every task
                   assignment carries the same one, which is why it cannot be the
                   line a reader scans. -->
              <span class="truncate text-[10px] font-semibold uppercase tracking-widest text-surface-400">
                {{ item.subject }}
              </span>
              <span class="shrink-0 text-2xs tabular-nums text-surface-400">
                {{ timeAgo(item.createdOnUtc) }}
              </span>
            </span>
            <!-- The content. Interpolated, never v-html: the stored body is
                 plain text so there is nothing to gain, and the realtime
                 payload for the same notification may carry email layout
                 markup, so there is something to lose.

                 UNREAD READS STRONG, READ READS MUTED. That contrast is the
                 whole differentiation: the dot marks a row unread, the muted
                 body marks a row read, and together they let a reader scan the
                 five for what's new without a filter to switch. -->
            <span
              class="mt-0.5 line-clamp-2 block pr-14 text-[13px] leading-snug"
              :class="item.readAt
                ? 'text-surface-500 dark:text-surface-400'
                : 'font-medium text-surface-800 dark:text-surface-200'"
            >
              {{ item.body }}
            </span>
          </span>
        </button>

        <!-- On hover, and always reachable by keyboard: an action that only
             exists under a mouse is an action half the users do not have.

             In the primary tone, which is what marks them as the two things on
             this row that DO something. Everything else in the panel is text
             being read. -->
        <div
          class="absolute bottom-2 right-3 flex items-center gap-1 opacity-0 transition group-hover:opacity-100 focus-within:opacity-100"
        >
          <button
            v-if="item.actionUrl"
            type="button"
            class="grid h-6 w-6 place-items-center text-primary-600 hover:bg-primary-50 dark:text-primary-400 dark:hover:bg-primary-950/40"
            :aria-label="`Open ${item.subject}`"
            @click.stop="open(item)"
          >
            <UIcon name="i-lucide-arrow-up-right" class="text-2xs" />
          </button>
          <!-- A read row has nothing left to clear. -->
          <button
            v-if="!item.readAt"
            type="button"
            class="grid h-6 w-6 place-items-center text-primary-600 hover:bg-primary-50 dark:text-primary-400 dark:hover:bg-primary-950/40"
            :aria-label="`Mark as read: ${item.subject}`"
            @click.stop="clear(item)"
          >
            <UIcon name="i-lucide-check" class="text-2xs" />
          </button>
        </div>
      </li>
    </ul>

    <div class="border-t border-surface-100 px-3 pt-2 dark:border-surface-700">
      <NuxtLink
        to="/notifications"
        class="block text-center text-xs text-primary-600 hover:underline dark:text-primary-400"
        @click="emit('opened')"
      >
        View all notifications
      </NuxtLink>
    </div>
  </div>
</template>
