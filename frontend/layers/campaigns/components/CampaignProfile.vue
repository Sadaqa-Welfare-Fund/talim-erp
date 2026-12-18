<script setup lang="ts">
/**
 * CampaignProfile — the campaign's facts, each said once: the run, Details
 * (manager, type, length), Tags, About and a quiet record line. On a desktop it
 * fills the rail under `CampaignIdentity`; on a phone (`compact`) it is the
 * About tab, and the run heads the page with the identity instead.
 *
 * The record line names dates only. `createdBy` / `lastModifiedBy` are the bare
 * identifiers an interceptor stamps — never a name, so never on screen.
 */
import type { CampaignDetail } from '~~/layers/campaigns/types/campaign'
import { campaignLength } from '~~/layers/campaigns/utils/campaign-run'

const props = defineProps<{ campaign: CampaignDetail, compact?: boolean }>()

const { formatDate } = useAppFormatters()

const length = computed(() => campaignLength(props.campaign))

const isSet = (iso: string | null) => !!iso && new Date(iso).getFullYear() > 1
const created = computed(() => (isSet(props.campaign.createdOnUtc) ? formatDate(props.campaign.createdOnUtc) : null))
const edited = computed(() => (isSet(props.campaign.lastModifiedOnUtc) ? formatDate(props.campaign.lastModifiedOnUtc) : null))

const label = 'text-2xs font-semibold uppercase tracking-wide text-surface-400'
</script>

<template>
  <div class="flex flex-col divide-y divide-surface-200 dark:divide-surface-700">
    <section v-if="!compact" aria-labelledby="campaign-run-label" class="py-4 first:pt-0">
      <h3 id="campaign-run-label" :class="label">Run</h3>
      <CampaignRun :campaign="campaign" class="mt-2" />
    </section>

    <section aria-labelledby="campaign-details-label" class="py-4 first:pt-0">
      <h3 id="campaign-details-label" :class="label">Details</h3>
      <dl data-test="campaign-details" class="mt-2 grid grid-cols-[7rem_1fr] gap-x-3 gap-y-2 text-[13px]">
        <dt class="text-surface-500 dark:text-surface-400">Manager</dt>
        <dd class="text-surface-800 dark:text-surface-100" :class="{ 'text-surface-400 dark:text-surface-500': !campaign.manager }">
          {{ campaign.manager?.name ?? 'Not assigned' }}
        </dd>
        <dt class="text-surface-500 dark:text-surface-400">Type</dt>
        <dd class="text-surface-800 dark:text-surface-100">{{ campaign.campaignType.name }}</dd>
        <dt class="text-surface-500 dark:text-surface-400">Length</dt>
        <dd class="tabular-nums text-surface-800 dark:text-surface-100">{{ length }}</dd>
      </dl>
    </section>

    <CampaignTags :campaign="campaign" />

    <section v-if="campaign.description" aria-labelledby="campaign-about-label" class="py-4">
      <h3 id="campaign-about-label" :class="label">About</h3>
      <p class="mt-2 whitespace-pre-line text-[13px] leading-relaxed text-surface-700 dark:text-surface-300">
        {{ campaign.description }}
      </p>
    </section>

    <p v-if="created" data-test="campaign-record" class="flex flex-col gap-0.5 py-4 text-2xs text-surface-400 last:pb-0">
      <span>Created {{ created }}</span>
      <span>{{ edited ? `Last edited ${edited}` : 'Not edited since' }}</span>
    </p>
  </div>
</template>
