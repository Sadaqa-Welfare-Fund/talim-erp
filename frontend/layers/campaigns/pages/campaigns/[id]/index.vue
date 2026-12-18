<script setup lang="ts">
import AppFailedState from '~~/layers/shared/components/AppFailedState.vue'
import { useCampaignStore } from '~~/layers/campaigns/stores/useCampaignStore'
import { srmReadGuard } from '~~/layers/shared/composables/useSrmAccess'

definePageMeta({
  title: 'Campaign',
  subtitle: 'Campaign profile and details',
  layout: 'dashboard',
  parent: { to: '/campaigns', label: 'Campaigns' },
  middleware: srmReadGuard('campaigns'),
})

const route = useRoute()
const id = computed(() => String(route.params.id))

// Variant B, "Profile rail": a desktop keeps the identity and the facts in a
// rail beside the tabs of work; a phone has no room beside, so the identity
// (with the run) heads the page and the facts become the About tab. Same
// breakpoint as the campaigns list.
const phone = useMediaQuery('(max-width: 767.98px)')

const campaign = useCampaignStore()
// `watch(immediate)` not `onMounted`: Router reuses this instance across
// `/campaigns/[id]` param changes (no `:key` on <NuxtPage>), so onMounted would
// not refire on an A→B navigation and the page would show stale data.
watch(id, (newId) => campaign.fetchOne(newId), { immediate: true })
</script>

<template>
  <section class="space-y-5">
    <!-- Loading -->
    <div v-if="campaign.loading && !campaign.current" class="flex justify-center py-16">
      <UIcon name="i-lucide-loader-circle" class="text-2xl text-surface-400 animate-spin" />
    </div>

    <!-- Failed read, then not found -->
    <!-- The read failed (5xx, network) — not a missing record. An alert
         statement with a retry, never the not-found statement below. -->
    <AppFailedState
      v-else-if="!campaign.current && campaign.error && !campaign.notFound"
      title="Campaign could not be loaded"
      subtitle="The request did not complete, so this campaign is not known to be missing. Try again."
      :retrying="campaign.loading"
      @retry="campaign.fetchOne(id)"
    />

    <AppEmptyState
      v-else-if="!campaign.current"
      icon="i-lucide-triangle-alert"
      title="Campaign not found"
      subtitle="This campaign could not be loaded. It may not exist or you may not have access."
    />

    <!-- Loaded: phone -->
    <template v-else-if="phone">
      <CampaignIdentity :campaign="campaign.current" compact />
      <CampaignDetailTabs :campaign="campaign.current" profile />
    </template>

    <!-- Loaded: rail beside the tabs; stacked until there is room for both. -->
    <div v-else class="grid grid-cols-1 items-start gap-5 lg:grid-cols-[23rem_minmax(0,1fr)]">
      <aside
        data-test="campaign-rail"
        aria-label="Campaign profile"
        class="flex flex-col gap-5 border border-surface-200 bg-surface-0 p-5 lg:sticky lg:top-4 dark:border-surface-700 dark:bg-surface-800"
      >
        <CampaignIdentity :campaign="campaign.current" />
        <CampaignProfile :campaign="campaign.current" class="border-t border-surface-200 pt-4 dark:border-surface-700" />
      </aside>
      <CampaignDetailTabs :campaign="campaign.current" class="min-w-0" />
    </div>
  </section>
</template>
