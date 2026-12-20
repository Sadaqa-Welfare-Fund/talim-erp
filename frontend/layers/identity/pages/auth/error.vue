<script setup lang="ts">
definePageMeta({ title: 'Authentication error', layout: 'auth' })
const route = useRoute()
const message = computed(() =>
  String(route.query.error ?? 'We couldn’t complete your sign-in. Please try again.'),
)
</script>

<template>
  <div
    class="w-full max-w-md border border-surface-200 bg-surface-0 p-8 text-center dark:border-surface-800 dark:bg-surface-800"
  >
    <span
      class="mx-auto mb-5 grid h-14 w-14 place-items-center bg-red-100 text-red-600 dark:bg-red-500/15 dark:text-red-400"
    >
      <UIcon name="i-lucide-triangle-alert" class="text-2xl" />
    </span>
    <h1 class="mb-2 text-xl font-bold text-surface-900 dark:text-surface-50">Sign-in failed</h1>
    <p class="mb-6 text-sm leading-relaxed text-surface-500 dark:text-surface-400">{{ message }}</p>
    <a href="/auth/keycloak/login" class="block">
      <UButton label="Try Again" icon="i-lucide-refresh-cw" class="w-full justify-center" />
    </a>
  </div>
</template>
