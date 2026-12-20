<script setup lang="ts">
/**
 * CampaignIdentity — what the campaign is and what can be done to it: icon,
 * name, status and type, and the manager's actions.
 *
 * It heads the profile rail on a desktop and the page on a phone (`compact`).
 * There it also carries the run — the one fact worth seeing from every tab —
 * and the status change moves behind the More button, into a sheet that says
 * what each move does.
 *
 * An Archived campaign is a dormant state: a neutral banner and a desaturated
 * icon tile. Only the exception is marked; the other states render normally.
 */
import type { CampaignDetail } from '~~/layers/campaigns/types/campaign'
import { statusTone } from '~~/layers/campaigns/constants/campaign-status'
import { entity } from '~~/layers/shared/theme/tokens'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'

const props = defineProps<{ campaign: CampaignDetail, compact?: boolean }>()

const { hasPermission } = useMyAccess()

const canManage = computed(() => hasPermission(srmPerm('campaigns', 'manage')))
const isArchived = computed(() => props.campaign.status.id === 'Archived')
const editTo = computed(() => `/campaigns/${props.campaign.id}/edit`)

// The module colour, desaturated for an archived campaign — the detail's analog
// of the row-dimming the lists use.
const iconClass = computed(() =>
  isArchived.value
    ? 'bg-surface-200 text-surface-500 dark:bg-surface-700 dark:text-surface-400'
    : entity.campaign,
)
</script>

<template>
  <div>
    <!-- A page state, not just a chip: the text is the accessible signal. -->
    <div
      v-if="isArchived"
      data-test="archived-banner"
      class="mb-4 flex items-center gap-2 border border-surface-200 bg-surface-100 px-3 py-2 text-[13px] font-medium text-surface-600 dark:border-surface-700 dark:bg-surface-800 dark:text-surface-300"
    >
      <UIcon name="i-lucide-inbox" class="text-sm text-surface-500 dark:text-surface-400" aria-hidden="true" />
      <span>This campaign is archived, removed from active listings</span>
    </div>

    <div class="flex items-start gap-3">
      <div
        class="flex shrink-0 items-center justify-center"
        :class="[iconClass, compact ? 'size-12 text-xl' : 'size-14 text-2xl']"
        aria-hidden="true"
      >
        <UIcon name="i-lucide-megaphone" />
      </div>
      <div class="min-w-0 flex-1">
        <h2 class="text-lg font-bold leading-tight text-surface-900 dark:text-surface-50">{{ campaign.name }}</h2>
        <div class="mt-1.5 flex flex-wrap items-center gap-1.5">
          <AppStatusChip :tone="statusTone(campaign.status.id)" :label="campaign.status.name" />
          <AppStatusChip :accent="entity.campaign" :label="campaign.campaignType.name" />
        </div>
      </div>

      <!-- Phone: the actions sit beside the name, icon-sized. -->
      <div v-if="compact && canManage" class="flex shrink-0 items-center gap-1">
        <UButton :to="editTo" color="neutral" variant="ghost" icon="i-lucide-pencil" aria-label="Edit campaign" />
        <CampaignStatusActions :campaign="campaign" sheet />
      </div>
    </div>

    <CampaignRun
      v-if="compact"
      :campaign="campaign"
      class="mt-4 border border-surface-200 bg-surface-0 p-3 dark:border-surface-700 dark:bg-surface-800"
    />

    <div v-if="!compact && canManage" class="mt-4 flex flex-wrap items-center gap-2">
      <UButton :to="editTo" color="neutral" variant="outline" icon="i-lucide-pencil" label="Edit campaign" />
      <CampaignStatusActions :campaign="campaign" />
    </div>
  </div>
</template>
