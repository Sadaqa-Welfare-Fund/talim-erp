<script setup lang="ts">
/**
 * Why the partners list holds no rows — shared by the desktop table's empty
 * slot and the phone list, so both say the same thing.
 *
 * A failed read is checked first: it leaves no rows, and without it the empty
 * statement would claim there are none.
 */
import AppFailedState from '~~/layers/shared/components/AppFailedState.vue'
import { usePartnersStore } from '~~/layers/partners/stores/usePartnersStore'

const partners = usePartnersStore()
</script>

<template>
  <AppFailedState
    v-if="partners.error"
    compact
    title="Partners could not be loaded"
    :retrying="partners.loading"
    @retry="partners.fetch()"
  />
  <AppEmptyState
    v-else-if="partners.hasActiveFilters"
    compact
    icon="i-lucide-search"
    title="No partners match your filters"
    subtitle="Try removing a filter to widen the results"
  >
    <template #action>
      <UButton
        color="neutral"
        variant="outline"
        label="Clear Filters"
        icon="i-lucide-funnel-x"
        @click="partners.resetFilters()"
      />
    </template>
  </AppEmptyState>
  <AppEmptyState
    v-else
    compact
    icon="i-lucide-building-2"
    title="No partners yet"
    subtitle="Create the first partner to get started"
  />
</template>
