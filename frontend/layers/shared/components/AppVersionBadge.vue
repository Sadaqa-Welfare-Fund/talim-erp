<script setup lang="ts">
const { data } = await useFetch<{ version: string }>('/api/version')
</script>

<template>
  <div
    class="fixed bottom-2 right-2 z-50 bg-surface-200/70 px-2 py-0.5 text-[10px] text-surface-600 dark:bg-surface-800/70 dark:text-surface-400"
  >
    {{ data?.version ?? 'dev' }}
  </div>
</template>
