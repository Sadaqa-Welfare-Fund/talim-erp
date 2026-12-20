<script setup lang="ts">
/**
 * Why the campaigns list is empty — shared by the desktop table and the phone
 * list. The failed read is checked first: a failed read leaves no rows, and
 * without it the empty statement below would claim there are none.
 */
import AppFailedState from '~~/layers/shared/components/AppFailedState.vue'
import { useCampaignsListStore } from '~~/layers/campaigns/stores/useCampaignsListStore'

const campaigns = useCampaignsListStore()
</script>

<template>
  <AppFailedState
    v-if="campaigns.error"
    compact
    title="Campaigns could not be loaded"
    :retrying="campaigns.loading"
    @retry="campaigns.fetch()"
  />
  <AppEmptyState
    v-else-if="campaigns.hasActiveFilters"
    compact
    icon="i-lucide-search"
    title="No campaigns match your filters"
    subtitle="Try removing a filter to widen the results"
  >
    <template #action>
      <UButton
        color="neutral"
        variant="outline"
        label="Clear Filters"
        icon="i-lucide-funnel-x"
        @click="campaigns.resetFilters()"
      />
    </template>
  </AppEmptyState>
  <AppEmptyState
    v-else
    compact
    icon="i-lucide-megaphone"
    title="No campaigns yet"
    subtitle="Create the first campaign to get started"
  />
</template>
