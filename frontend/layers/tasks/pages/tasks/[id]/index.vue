<script setup lang="ts">
/**
 * /tasks/:id — an address, not a page. `task-selected-redirect` sends the caller
 * on to `/tasks?task={id}` once the read guard has let them through.
 */
import { srmReadGuard } from '~~/layers/shared/composables/useSrmAccess'

definePageMeta({
  layout: 'dashboard',
  middleware: [srmReadGuard('tasks'), 'task-selected-redirect'],
})
</script>

<template>
  <div />
</template>
