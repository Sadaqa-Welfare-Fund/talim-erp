<script setup lang="ts">
import { useContactStore } from '~~/layers/contacts/stores/useContactStore'
import { srmManageGuard } from '~~/layers/shared/composables/useSrmAccess'

definePageMeta({
  title: 'Edit contact',
  subtitle: 'Update the contact profile',
  layout: 'dashboard',
  // Route-level gate: manage required to reach the edit form.
  middleware: srmManageGuard('contacts'),
})

const route = useRoute()
const id = computed(() => String(route.params.id))

// The topbar back-arrow reads `route.meta.parent`; set it at runtime since the
// target carries the dynamic id (definePageMeta is build-time, can't use useRoute).
route.meta.parent = { to: `/contacts/${id.value}`, label: 'Contact' }

const contact = useContactStore()
// `watch(immediate)` not `onMounted`: Router reuses this instance across param
// changes (no `:key` on <NuxtPage>), so onMounted would not refire on an A→B nav.
watch(id, (newId) => contact.fetchOne(newId), { immediate: true })
</script>

<template>
  <section>
    <!-- Loading -->
    <div v-if="contact.loading" class="flex justify-center py-16">
      <UIcon name="i-lucide-loader-circle" class="text-2xl text-surface-400 animate-spin" />
    </div>

    <!-- Error / not found -->
    <AppEmptyState
      v-else-if="!contact.current"
      icon="i-lucide-triangle-alert"
      title="Contact not found"
      subtitle="This contact could not be loaded. It may not exist or you may not have access."
    />

    <!-- Loaded → prefilled edit form -->
    <ContactForm v-else mode="edit" :initial="contact.current" />
  </section>
</template>
