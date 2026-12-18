<script setup lang="ts">
import { srmManageGuard } from '~~/layers/shared/composables/useSrmAccess'

definePageMeta({
  title: 'New Contact',
  subtitle: 'Add a contact to your network',
  layout: 'dashboard',
  parent: { to: '/contacts', label: 'Contacts' },
  // Route-level gate: manage required to reach the form (redirects to the list).
  middleware: srmManageGuard('contacts'),
})
</script>

<template>
  <section>
    <ContactForm />
  </section>
</template>
