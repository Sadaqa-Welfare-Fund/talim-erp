<script setup lang="ts">
import { useCampaignStore } from '~~/layers/campaigns/stores/useCampaignStore'
import { srmManageGuard } from '~~/layers/shared/composables/useSrmAccess'

definePageMeta({
  title: 'Edit campaign',
  subtitle: 'Update the campaign profile',
  layout: 'dashboard',
  middleware: srmManageGuard('campaigns'),
})

const route = useRoute()
const id = computed(() => String(route.params.id))

// The topbar back-arrow reads `route.meta.parent`; set it at runtime since the
// target carries the dynamic id.
route.meta.parent = { to: `/campaigns/${id.value}`, label: 'Campaign' }

const campaign = useCampaignStore()
// `watch(immediate)` not `onMounted`: Router reuses this instance across param
// changes (no `:key` on <NuxtPage>), so onMounted would not refire on an A→B nav.
watch(id, (newId) => campaign.fetchOne(newId), { immediate: true })
</script>

<template>
  <section>
    <div v-if="campaign.loading" class="flex justify-center py-16">
      <UIcon name="i-lucide-loader-circle" class="text-2xl text-surface-400 animate-spin" />
    </div>

    <AppEmptyState
      v-else-if="!campaign.current"
      icon="i-lucide-triangle-alert"
      title="Campaign not found"
      subtitle="This campaign could not be loaded. It may not exist or you may not have access."
    />

    <CampaignForm v-else mode="edit" :initial="campaign.current" />
  </section>
</template>
