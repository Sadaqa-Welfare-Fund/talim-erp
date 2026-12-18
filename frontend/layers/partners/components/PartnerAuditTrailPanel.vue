<script setup lang="ts">
/**
 * PartnerAuditTrailPanel — the partner's recorded activity, newest first.
 *
 * A timeline rather than a table: the trail is read for the ORDER of events as
 * much as their contents.
 *
 * Paged at a fixed five — the same size every partner detail panel uses — not an
 * accumulating feed. This was built the other way
 * first — "load older entries", so the sequence never broke across a page
 * boundary — and reversed because accumulation has no ceiling: the panel grew
 * without limit inside a tab sharing the page with everything else. A page
 * boundary is the smaller cost.
 *
 * Labels are derived from the action identifier, not mapped — an action the
 * backend adds later renders as words with a neutral marker, no release needed.
 */
import type { PartnerActivityEntry } from '~~/layers/partners/types/partner'
import { usePartnerActivityStore } from '~~/layers/partners/stores/usePartnerActivityStore'
import { activityMarker, ACTIVITY_TONE_CLASSES } from '~~/layers/shared/constants/activity-markers'

const props = defineProps<{ partnerId: string }>()

const activity = usePartnerActivityStore()
const { formatDateTime, humanize } = useAppFormatters()

// The tab strip is lazy, so this component mounts each time the tab is opened —
// which is what keeps the trail fresh after the user acts on the partner.
onMounted(() => activity.loadFor(props.partnerId))

function markerClass(entry: PartnerActivityEntry): string {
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
    subtitle="Changes to this partner will be recorded here."
  />

  <div v-else>
    <UTimeline :items="activity.items" orientation="vertical" size="xs">
      <template #indicator="{ item }: { item: PartnerActivityEntry }">
        <span
          class="flex h-7 w-7 shrink-0 items-center justify-center rounded-full ledger-round"
          :class="markerClass(item)"
        >
          <UIcon :name="activityMarker(item.action).icon" class="text-xs" />
        </span>
      </template>

      <template #wrapper="{ item }: { item: PartnerActivityEntry }">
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
          <!-- `actor`, NOT `createdBy`: both name the same person and only one of
               them can be read. The trail rendered the id for as long as the API
               left attribution null, and printed a GUID the moment it stopped.

               Omitted rather than placeheld when there is no actor — old entries
               carry none and never will. The trail is therefore mixed. -->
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
