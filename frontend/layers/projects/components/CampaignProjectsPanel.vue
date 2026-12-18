<script setup lang="ts">
/**
 * CampaignProjectsPanel — a campaign's projects, as a paged roster.
 *
 * The twin of `PartnerProjectsPanel`, scoped by campaign instead of partner
 * (`useProjectsStore.loadForCampaign`). It carries a Partner column — the partner
 * varies across a campaign's projects, whereas the partner tab omitted it — and a
 * Create-project trigger that opens the shared modal with the campaign locked.
 *
 * Cancelled/Rejected rows are dimmed (never removed); a null endDate with
 * isOngoing reads "Ongoing".
 */
import type { Project, ProjectDetail } from '~~/layers/projects/types/project'
import { useProjectsStore } from '~~/layers/projects/stores/useProjectsStore'
import { statusTone, priorityTone, isMutedStatus, ALL_STATUSES_OPTION } from '~~/layers/projects/constants/project-status'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { entity } from '~~/layers/shared/theme/tokens'
import type { AppDataTableColumn } from '~~/layers/shared/components/AppDataTable.vue'

const props = defineProps<{ campaignId: string, campaignName: string, writable: boolean }>()

const projects = useProjectsStore()
const catalogues = useCataloguesStore()
const { formatDate } = useAppFormatters()
const { hasPermission } = useMyAccess()

onMounted(() => {
  projects.loadForCampaign(props.campaignId)
  catalogues.ensureLoaded(['projectStatus'])
})

// Quick-create: add a project for this campaign in place, then refresh.
const canManage = computed(() => hasPermission(srmPerm('projects', 'manage')))
const showCreate = ref(false)
function onCreated(_project: ProjectDetail) {
  projects.loadForCampaign(props.campaignId)
}

const statusOptions = computed(() => [ALL_STATUSES_OPTION, ...catalogues.options('projectStatus')])

const selectedStatus = computed({
  get: () => projects.query.status ?? ALL_STATUSES_OPTION.id,
  set: (id: string) => {
    projects.setStatusFilter(id === ALL_STATUSES_OPTION.id ? undefined : id)
  },
})

function rowClass(data: Project) {
  return isMutedStatus(data.status?.id) ? 'opacity-55' : undefined
}

function periodEnd(p: Project): string {
  if (p.endDate) return formatDate(p.endDate)
  return p.isOngoing ? 'Ongoing' : '—'
}

const columns: AppDataTableColumn[] = [
  { key: 'project', header: 'Project' },
  { key: 'partner', header: 'Partner' },
  { key: 'country', header: 'Country' },
  { key: 'status', header: 'Status' },
  { key: 'priority', header: 'Priority' },
  { key: 'timeline', header: 'Timeline' },
]
</script>

<template>
  <div>
    <div class="mb-4 flex flex-wrap items-center justify-between gap-3">
      <p class="text-[13px] font-semibold text-surface-800 dark:text-surface-200">
        {{ projects.totalCount }} {{ projects.totalCount === 1 ? 'project' : 'projects' }}
      </p>
      <div class="flex items-center gap-2">
        <USelect
          v-model="selectedStatus"
          :items="statusOptions"
          label-key="name"
          value-key="id"
          size="sm"
          class="w-48"
          aria-label="Filter by status"
        />
        <UTooltip v-if="canManage" :text="writable ? undefined : 'Completed or archived campaigns cannot take new projects'" :content="{ side: 'top' }">
          <UButton
            label="Create Project"
            icon="i-lucide-plus"
            :disabled="!writable"
            @click="showCreate = true"
          />
        </UTooltip>
      </div>
    </div>

    <ProjectCreateModal
      v-model:visible="showCreate"
      :campaign-id="campaignId"
      :campaign-name="campaignName"
      @created="onCreated"
    />

    <AppDataTable
      :value="projects.items"
      :loading="projects.loading"
      lazy
      :row-class="rowClass"
      variant="bare"
      data-key="id"
      :columns="columns"
    >
      <template #empty>
        <AppEmptyState
          compact
          icon="i-lucide-folder"
          title="No projects"
          :subtitle="projects.hasStatusFilter
            ? 'No projects match this status. Choose “All statuses” to see the rest.'
            : 'This campaign has no projects on record.'"
        />
      </template>

      <template #project-cell="{ row: data }: { row: Project }">
        <div class="min-w-0">
          <p class="font-mono text-[10px] tracking-tight text-surface-400">{{ data.code }}</p>
          <NuxtLink
            :to="`/projects/${data.id}`"
            class="block truncate text-[13px] font-semibold text-primary-600 hover:underline dark:text-primary-400"
          >
            {{ data.title }}
          </NuxtLink>
          <p class="truncate text-2xs text-surface-400">{{ data.projectType?.name || '—' }}</p>
        </div>
      </template>

      <template #partner-cell="{ row: data }: { row: Project }">
        <!-- A chip in the PARTNER module's colour. The row's own link, up in
             the Project column, stays a primary link: that one is this row's
             identity, while this one points at another module. -->
        <NuxtLink
          :to="`/partners/${data.partner.id}`"
          class="inline-flex max-w-[14rem] items-center gap-1.5 px-2 py-0.5 text-2xs font-medium transition hover:brightness-95 dark:hover:brightness-110"
          :class="entity.partner"
        >
          <UIcon name="i-lucide-building-2" class="text-[10px]" />
          <span class="truncate">{{ data.partner.name }}</span>
        </NuxtLink>
      </template>

      <template #country-cell="{ row: data }: { row: Project }">
        <span class="flex items-center gap-1.5 text-[13px] text-surface-600 dark:text-surface-400">
          <UIcon name="i-lucide-map-pin" class="text-2xs text-surface-400" />
          {{ data.country?.name || '—' }}
        </span>
      </template>

      <template #status-cell="{ row: data }: { row: Project }">
        <div class="flex items-center gap-1.5">
          <AppStatusChip
            v-if="data.status"
            :tone="statusTone(data.status.id)"
            :label="data.status.name"
          />
          <span v-else class="text-surface-400">—</span>
          <AppStatusChip v-if="data.isPaused" tone="warn" label="Paused" />
          <AppStatusChip v-if="data.isDelayed" tone="danger" label="Delayed" />
        </div>
      </template>

      <template #priority-cell="{ row: data }: { row: Project }">
        <AppStatusChip
          v-if="data.priority"
          :tone="priorityTone(data.priority.id)"
          :label="data.priority.name"
        />
        <span v-else class="text-surface-400">—</span>
      </template>

      <template #timeline-cell="{ row: data }: { row: Project }">
        <div class="text-[13px] text-surface-600 tabular-nums dark:text-surface-400">
          <p class="flex items-center gap-1.5">
            <UIcon name="i-lucide-calendar" class="text-xs text-surface-400" />
            {{ data.startDate ? formatDate(data.startDate) : '—' }}
          </p>
          <p class="pl-[18px] text-2xs text-surface-400">→ {{ periodEnd(data) }}</p>
        </div>
      </template>
    </AppDataTable>

    <AppPaginator
      :rows="projects.query.pageSize"
      :total-records="projects.totalCount"
      :page-number="projects.query.pageNumber"
      @page="projects.setPage($event)"
    />
  </div>
</template>
