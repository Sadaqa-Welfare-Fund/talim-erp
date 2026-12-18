<script setup lang="ts">
import { srmManageGuard } from '~~/layers/shared/composables/useSrmAccess'

definePageMeta({
  title: 'New Campaign',
  subtitle: 'Start a fundraising or implementation campaign',
  layout: 'dashboard',
  parent: { to: '/campaigns', label: 'Campaigns' },
  middleware: srmManageGuard('campaigns'),
})
</script>

<template>
  <section>
    <CampaignForm mode="create" />
  </section>
</template>
