<script setup lang="ts">
/**
 * ContactTags — the shared `RecordTagsCard` wired to the contact: gated on contacts manage, saved through the store's tags-only
 * `setTags`. A reader with nothing to read gets no section; a manager always gets it, to add the first tag.
 */
import type { ContactDetail } from '~~/layers/contacts/types/contact'
import { useContactStore } from '~~/layers/contacts/stores/useContactStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'

const props = defineProps<{ contact: ContactDetail }>()

const { hasPermission } = useMyAccess()
const store = useContactStore()

const canManage = computed(() => hasPermission(srmPerm('contacts', 'manage')))
const save = (tagIds: string[]) => store.setTags(props.contact.id, tagIds)
</script>

<template>
  <RecordTagsCard
    v-if="canManage || contact.tags.length"
    :tags="contact.tags"
    :can-manage="canManage"
    entity="contact"
    :subject="contact.name"
    :save="save"
  />
</template>
