<script setup lang="ts">
import { useProjectStore } from '~~/layers/projects/stores/useProjectStore'
import { srmManageGuard } from '~~/layers/shared/composables/useSrmAccess'

definePageMeta({
  title: 'Edit Project',
  subtitle: 'Update project details',
  layout: 'dashboard',
  middleware: srmManageGuard('projects'),
})

const route = useRoute()
const id = computed(() => String(route.params.id))

// The topbar back-arrow reads `route.meta.parent`; set it at runtime since the
// target carries the dynamic id (definePageMeta is build-time, can't use useRoute).
route.meta.parent = { to: `/projects/${id.value}`, label: 'Project' }

const project = useProjectStore()
// `watch(immediate)` not `onMounted`: Router reuses this instance across id
// changes, so onMounted would not refire on an A→B nav.
watch(id, (newId) => project.fetchOne(newId), { immediate: true })
</script>

<template>
  <section>
    <!-- Loading (initial only) -->
    <div v-if="project.loading && !project.current" class="flex justify-center py-16">
      <UIcon name="i-lucide-loader-circle" class="text-2xl text-surface-400 animate-spin" />
    </div>

    <!-- Not found -->
    <AppEmptyState
      v-else-if="!project.current"
      icon="i-lucide-triangle-alert"
      title="Project not found"
      subtitle="This project could not be loaded. It may not exist or you may not have access."
    />

    <ProjectForm v-else mode="edit" :initial="project.current" />
  </section>
</template>
