<script setup lang="ts">
/**
 * Why the contacts list holds no rows — shared by the desktop table's empty
 * slot and the phone list, so both say the same thing.
 */
import AppFailedState from '~~/layers/shared/components/AppFailedState.vue'
import { useContactsListStore } from '~~/layers/contacts/stores/useContactsListStore'

const contacts = useContactsListStore()
</script>

<template>
  <!-- Checked first: a failed read leaves no rows, and without this the
       empty statement below would claim there are none. -->
  <AppFailedState
    v-if="contacts.error"
    compact
    title="Contacts could not be loaded"
    :retrying="contacts.loading"
    @retry="contacts.fetch()"
  />
  <AppEmptyState
    v-else-if="contacts.hasActiveFilters"
    compact
    icon="i-lucide-search"
    title="No contacts match your filters"
    subtitle="Try removing a filter to widen the results"
  >
    <template #action>
      <UButton
        color="neutral"
        variant="outline"
        label="Clear Filters"
        icon="i-lucide-funnel-x"
        @click="contacts.resetFilters()"
      />
    </template>
  </AppEmptyState>
  <AppEmptyState
    v-else
    compact
    icon="i-lucide-id-card"
    title="No contacts yet"
    subtitle="Add the first contact to get started"
  />
</template>
