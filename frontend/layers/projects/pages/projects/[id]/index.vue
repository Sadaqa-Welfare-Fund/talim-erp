<script setup lang="ts">
import AppFailedState from '~~/layers/shared/components/AppFailedState.vue'
import { useProjectStore } from '~~/layers/projects/stores/useProjectStore'
import { srmReadGuard } from '~~/layers/shared/composables/useSrmAccess'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'

definePageMeta({
  title: 'Project',
  subtitle: 'Project profile and details',
  layout: 'dashboard',
  parent: { to: '/projects', label: 'Projects' },
  middleware: srmReadGuard('projects'),
})

const route = useRoute()
const id = computed(() => String(route.params.id))

// A desktop keeps the identity, the lifecycle, who delivers the project and its tags in a rail
// beside the tabs; the rest of the facts live in the Overview tab. A phone has
// no room beside, so the identity (with the run and the pause) heads the page.
// Same breakpoint as the projects list.
const phone = useMediaQuery('(max-width: 767.98px)')

const { hasPermission } = useMyAccess()
const canManage = computed(() => hasPermission(srmPerm('projects', 'manage')))

const project = useProjectStore()
// `watch(immediate)` not `onMounted`: Router reuses this instance across
// `/projects/[id]` param changes, so onMounted would not refire on an A→B nav.
watch(id, (newId) => project.fetchOne(newId), { immediate: true })
</script>

<template>
  <section class="space-y-5">
    <!-- Loading -->
    <div v-if="project.loading && !project.current" class="flex justify-center py-16">
      <UIcon name="i-lucide-loader-circle" class="text-2xl text-surface-400 animate-spin" />
    </div>

    <!-- Failed read, then not found -->
    <!-- The read failed (5xx, network) — not a missing record. An alert
         statement with a retry, never the not-found statement below. -->
    <AppFailedState
      v-else-if="!project.current && project.error && !project.notFound"
      title="Project could not be loaded"
      subtitle="The request did not complete, so this project is not known to be missing. Try again."
      :retrying="project.loading"
      @retry="project.fetchOne(id)"
    />

    <AppEmptyState
      v-else-if="!project.current"
      icon="i-lucide-triangle-alert"
      title="Project not found"
      subtitle="This project could not be loaded. It may not exist or you may not have access."
    />

    <!-- Loaded: phone -->
    <template v-else-if="phone">
      <ProjectIdentity :project="project.current" compact />
      <ProjectDetailTabs :project="project.current" compact />
    </template>

    <!-- Loaded: the edit at the top right, as on the other detail pages; then
         the rail beside the tabs, stacked until there is room for both. -->
    <template v-else>
      <div v-if="canManage" data-test="project-page-actions" class="flex flex-wrap justify-end gap-2">
        <UButton :to="`/projects/${project.current.id}/edit`" color="neutral" variant="outline" icon="i-lucide-pencil" label="Edit project" />
      </div>
      <div class="grid grid-cols-1 items-start gap-5 lg:grid-cols-[23rem_minmax(0,1fr)]">
        <aside
          data-test="project-rail"
          aria-label="Project profile"
          class="flex flex-col gap-5 border border-surface-200 bg-surface-0 p-5 lg:sticky lg:top-4 dark:border-surface-700 dark:bg-surface-800"
        >
          <ProjectIdentity :project="project.current" />
          <ProjectLifecycleCard :project="project.current" class="border-t border-surface-200 pt-4 dark:border-surface-700" />
          <div class="flex flex-col divide-y divide-surface-200 border-t border-surface-200 dark:divide-surface-700 dark:border-surface-700">
            <ProjectDeliveredBy :project="project.current" class="py-4" />
            <ProjectTags :project="project.current" />
          </div>
        </aside>
        <ProjectDetailTabs :project="project.current" class="min-w-0" />
      </div>
    </template>
  </section>
</template>
