<script setup lang="ts">
/**
 * PartnerTags — the shared `RecordTagsCard` wired to the partner: gated on partners manage, saved through the store's tags-only
 * `setTags`. A rail section, as `ProjectTags` is: the rail's divided list draws its borders. A reader with nothing to read
 * gets no section; a manager always gets it, to add the first tag.
 */
import type { PartnerDetail } from '~~/layers/partners/types/partner'
import { usePartnerStore } from '~~/layers/partners/stores/usePartnerStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'

const props = defineProps<{ partner: PartnerDetail }>()

const { hasPermission } = useMyAccess()
const store = usePartnerStore()

const canManage = computed(() => hasPermission(srmPerm('partners', 'manage')))
const save = (tagIds: string[]) => store.setTags(props.partner.id, tagIds)
</script>

<template>
  <RecordTagsCard
    v-if="canManage || partner.tags.length"
    :tags="partner.tags"
    :can-manage="canManage"
    entity="partner"
    :subject="partner.name"
    :save="save"
  />
</template>
