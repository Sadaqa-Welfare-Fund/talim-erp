<script setup lang="ts">
import { usePartnerStore } from '~~/layers/partners/stores/usePartnerStore'
import { srmManageGuard } from '~~/layers/shared/composables/useSrmAccess'

definePageMeta({
  title: 'Edit partner',
  subtitle: 'Update the partner profile',
  layout: 'dashboard',
  // Route-level gate: manage required to reach the edit form.
  middleware: srmManageGuard('partners'),
})

const route = useRoute()
const id = computed(() => String(route.params.id))

// The topbar back-arrow reads `route.meta.parent`; set it at runtime since the
// target carries the dynamic id (definePageMeta is build-time, can't use useRoute).
route.meta.parent = { to: `/partners/${id.value}`, label: 'Partner' }

const partner = usePartnerStore()
// `watch(immediate)` not `onMounted`: Router reuses this instance across param
// changes (no `:key` on <NuxtPage>), so onMounted would not refire on an A→B nav.
watch(id, (newId) => partner.fetchOne(newId), { immediate: true })
</script>

<template>
  <section>
    <!-- Loading -->
    <div v-if="partner.loading" class="flex justify-center py-16">
      <UIcon name="i-lucide-loader-circle" class="text-2xl text-surface-400 animate-spin" />
    </div>

    <!-- Error / not found -->
    <AppEmptyState
      v-else-if="!partner.current"
      icon="i-lucide-triangle-alert"
      title="Partner not found"
      subtitle="This partner could not be loaded. It may not exist or you may not have access."
    />

    <!-- Loaded → prefilled edit form -->
    <PartnerForm v-else mode="edit" :initial="partner.current" />
  </section>
</template>
