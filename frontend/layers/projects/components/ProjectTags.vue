<script setup lang="ts">
/**
 * ProjectTags — the shared `RecordTagsCard` wired to the project: gated on projects manage, saved through the store's tags-only
 * `setTags`. A reader with nothing to read gets no section; a manager always gets it, to add the first tag.
 */
import type { ProjectDetail } from '~~/layers/projects/types/project'
import { useProjectStore } from '~~/layers/projects/stores/useProjectStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'

const props = defineProps<{ project: ProjectDetail }>()

const { hasPermission } = useMyAccess()
const store = useProjectStore()

const canManage = computed(() => hasPermission(srmPerm('projects', 'manage')))
const save = (tagIds: string[]) => store.setTags(props.project.id, tagIds)
</script>

<template>
  <RecordTagsCard
    v-if="canManage || project.tags.length"
    :tags="project.tags"
    :can-manage="canManage"
    entity="project"
    :subject="project.title"
    :save="save"
  />
</template>
