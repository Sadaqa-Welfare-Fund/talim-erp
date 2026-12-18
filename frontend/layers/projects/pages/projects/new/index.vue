<script setup lang="ts">
import { srmManageGuard } from '~~/layers/shared/composables/useSrmAccess'

definePageMeta({
  title: 'New Project',
  subtitle: 'Set up a new project delivery',
  layout: 'dashboard',
  parent: { to: '/projects', label: 'Projects' },
  middleware: srmManageGuard('projects'),
})
</script>

<template>
  <section>
    <ProjectForm />
  </section>
</template>
