<script setup lang="ts">
import { srmManageGuard } from '~~/layers/shared/composables/useSrmAccess'

definePageMeta({
  title: 'New Partner',
  subtitle: 'Create an implementation partner',
  layout: 'dashboard',
  parent: { to: '/partners', label: 'Partners' },
  // Route-level gate: manage required to reach the form (redirects to the list).
  middleware: srmManageGuard('partners'),
})
</script>

<template>
  <section>
    <PartnerForm />
  </section>
</template>
