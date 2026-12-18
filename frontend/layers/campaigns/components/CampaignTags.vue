<script setup lang="ts">
/**
 * CampaignTags — the shared `RecordTagsCard` wired to the campaign: gated on campaigns manage, saved through the store's tags-only
 * `setTags`. A reader with nothing to read gets no section; a manager always gets it, to add the first tag.
 */
import type { CampaignDetail } from '~~/layers/campaigns/types/campaign'
import { useCampaignStore } from '~~/layers/campaigns/stores/useCampaignStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'

const props = defineProps<{ campaign: CampaignDetail }>()

const { hasPermission } = useMyAccess()
const store = useCampaignStore()

const canManage = computed(() => hasPermission(srmPerm('campaigns', 'manage')))
const save = (tagIds: string[]) => store.setTags(props.campaign.id, tagIds)
</script>

<template>
  <RecordTagsCard
    v-if="canManage || campaign.tags.length"
    :tags="campaign.tags"
    :can-manage="canManage"
    entity="campaign"
    :subject="campaign.name"
    :save="save"
  />
</template>
