<script setup lang="ts">
import AppFailedState from '~~/layers/shared/components/AppFailedState.vue'
import { useContactStore } from '~~/layers/contacts/stores/useContactStore'
import { srmReadGuard } from '~~/layers/shared/composables/useSrmAccess'

definePageMeta({
  title: 'Contact',
  subtitle: 'Contact profile and details',
  layout: 'dashboard',
  // Surfaces a back arrow in the topbar to the contacts list.
  parent: { to: '/contacts', label: 'Contacts' },
  middleware: srmReadGuard('contacts'),
})

const route = useRoute()
const id = computed(() => String(route.params.id))

// Variant A, "Profile rail": a desktop keeps the identity and the facts in a
// rail beside the tabs of work; a phone has no room beside, so the identity
// heads the page and the facts become the first tab. Same breakpoint as the
// contacts list.
const phone = useMediaQuery('(max-width: 767.98px)')

const contact = useContactStore()
// `watch(immediate)` not `onMounted`: Router reuses this instance across
// `/contacts/[id]` param changes (no `:key` on <NuxtPage>), so onMounted would
// not refire on an A→B navigation and the page would show stale data.
watch(id, (newId) => contact.fetchOne(newId), { immediate: true })
</script>

<template>
  <section class="space-y-5">
    <!-- Loading -->
    <div v-if="contact.loading" class="flex justify-center py-16">
      <UIcon name="i-lucide-loader-circle" class="text-2xl text-surface-400 animate-spin" />
    </div>

    <!-- Failed read, then not found -->
    <!-- The read failed (5xx, network) — not a missing record. An alert
         statement with a retry, never the not-found statement below. -->
    <AppFailedState
      v-else-if="!contact.current && contact.error && !contact.notFound"
      title="Contact could not be loaded"
      subtitle="The request did not complete, so this contact is not known to be missing. Try again."
      :retrying="contact.loading"
      @retry="contact.fetchOne(id)"
    />

    <AppEmptyState
      v-else-if="!contact.current"
      icon="i-lucide-triangle-alert"
      title="Contact not found"
      subtitle="This contact could not be loaded. It may not exist or you may not have access."
    />

    <!-- Loaded: phone -->
    <template v-else-if="phone">
      <ContactIdentity :contact="contact.current" compact />
      <ContactDetailTabs :contact="contact.current" profile />
    </template>

    <!-- Loaded: rail beside the tabs; stacked until there is room for both. -->
    <div v-else class="grid grid-cols-1 items-start gap-5 lg:grid-cols-[22rem_minmax(0,1fr)]">
      <aside
        data-test="contact-rail"
        aria-label="Contact profile"
        class="flex flex-col gap-5 border border-surface-200 bg-surface-0 p-5 lg:sticky lg:top-4 dark:border-surface-700 dark:bg-surface-800"
      >
        <ContactIdentity :contact="contact.current" />
        <ContactProfile :contact="contact.current" class="border-t border-surface-200 pt-4 dark:border-surface-700" />
      </aside>
      <ContactDetailTabs :contact="contact.current" class="min-w-0" />
    </div>
  </section>
</template>
