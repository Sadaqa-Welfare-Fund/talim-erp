<script setup lang="ts">
/**
 * Why the projects list is empty — shared by the desktop table and the phone
 * list. The failed read is checked first: a failed read leaves no rows, and
 * without it the empty statement below would claim there are none.
 */
import AppFailedState from '~~/layers/shared/components/AppFailedState.vue'
import { useProjectsListStore } from '~~/layers/projects/stores/useProjectsListStore'

const projects = useProjectsListStore()
</script>

<template>
  <AppFailedState
    v-if="projects.error"
    compact
    title="Projects could not be loaded"
    :retrying="projects.loading"
    @retry="projects.fetch()"
  />
  <AppEmptyState
    v-else-if="projects.hasActiveFilters"
    compact
    icon="i-lucide-search"
    title="No projects match your filters"
    subtitle="Try removing a filter to widen the results"
  >
    <template #action>
      <UButton
        color="neutral"
        variant="outline"
        label="Clear Filters"
        icon="i-lucide-funnel-x"
        @click="projects.resetFilters()"
      />
    </template>
  </AppEmptyState>
  <AppEmptyState
    v-else
    compact
    icon="i-lucide-folder"
    title="No projects yet"
    subtitle="Create the first project to get started"
  />
</template>
