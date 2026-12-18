<script setup lang="ts">
/**
 * ContactAuditTrailPanel — the contact's recorded activity, newest first.
 *
 * A timeline rather than a table: the trail is read for the ORDER of events as
 * much as their contents. Paged at a fixed five. Labels are derived from the
 * action identifier (not mapped) so a backend-added action renders as words on
 * day one — reusing the partner audit marker/tone derivation directly, since it
 * carries no partner-specific assumptions.
 */
import type { ContactActivityEntry } from '~~/layers/contacts/types/contact'
import { useContactActivityStore } from '~~/layers/contacts/stores/useContactActivityStore'
import { activityMarker, ACTIVITY_TONE_CLASSES } from '~~/layers/shared/constants/activity-markers'

const props = defineProps<{ contactId: string }>()

const activity = useContactActivityStore()
const { formatDateTime, humanize } = useAppFormatters()

// The tab strip is lazy, so this mounts each time the tab is opened — which is
// what keeps the trail fresh after the contact changes elsewhere.
onMounted(() => activity.loadFor(props.contactId))

function markerClass(entry: ContactActivityEntry): string {
  return ACTIVITY_TONE_CLASSES[activityMarker(entry.action).tone]
}
</script>

<template>
  <div v-if="activity.loading && !activity.items.length" class="flex justify-center py-12">
    <UIcon name="i-lucide-loader-circle" class="text-2xl text-surface-400 animate-spin" />
  </div>

  <AppEmptyState
    v-else-if="!activity.items.length"
    compact
    icon="i-lucide-history"
    title="No activity yet"
    subtitle="Changes to this contact will be recorded here."
  />

  <div v-else>
    <UTimeline :items="activity.items" orientation="vertical" size="xs">
      <template #indicator="{ item }: { item: ContactActivityEntry }">
        <span
          class="flex h-7 w-7 shrink-0 items-center justify-center rounded-full ledger-round"
          :class="markerClass(item)"
        >
          <UIcon :name="activityMarker(item.action).icon" class="text-xs" />
        </span>
      </template>

      <template #wrapper="{ item }: { item: ContactActivityEntry }">
        <div class="pb-5">
          <div class="flex flex-wrap items-baseline justify-between gap-2">
            <p class="text-[13px] font-semibold text-surface-800 dark:text-surface-200">
              {{ humanize(item.action) }}
            </p>
            <span class="text-2xs tabular-nums text-surface-400">
              {{ formatDateTime(item.occurredOnUtc) }}
            </span>
          </div>
          <p class="mt-0.5 text-xs text-surface-500 dark:text-surface-400">{{ item.description }}</p>
          <p v-if="item.actor" class="mt-1 text-2xs text-surface-400">By {{ item.actor.name }}</p>
        </div>
      </template>
    </UTimeline>

    <AppPaginator
      :rows="activity.pageSize"
      :total-records="activity.totalCount"
      :page-number="activity.pageNumber"
      @page="activity.setPage($event)"
    />
  </div>
</template>
