<script setup lang="ts">
/**
 * ProjectTasksPanel — a project's tasks, as a paged roster.
 *
 * The task-side twin of `CampaignProjectsPanel`, scoped by project
 * (`useTasksPanelStore.loadForProject`). Lives in the TASKS layer rather than in
 * projects: the layer that owns the data owns the rendering of it, the same
 * direction `PartnerProjectsPanel` already runs from projects into partners.
 *
 * NO "Related to" COLUMN. Every row here belongs to the project on screen, so
 * the column would repeat the page on every line — the same call
 * `PartnerProjectsPanel` makes in dropping Partner, while `CampaignProjectsPanel`
 * keeps it because a campaign's projects span partners.
 *
 * Cancelled rows are dimmed, never removed. The create trigger opens a modal
 * with the project locked, and is disabled — with a tooltip — when the project
 * is terminal.
 */
import type { TaskDetail, TaskListItem } from '~~/layers/tasks/types/task'
import { TASK_PAGES } from '~~/layers/tasks/constants/task-routes'
import { useTasksPanelStore } from '~~/layers/tasks/stores/useTasksPanelStore'
import {
  statusTone,
  priorityTone,
  isMutedStatus,
  ALL_TASK_STATUSES_OPTION,
} from '~~/layers/tasks/constants/task-status'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { entity } from '~~/layers/shared/theme/tokens'
import type { AppDataTableColumn } from '~~/layers/shared/components/AppDataTable.vue'
import type { StatusFlag } from '~~/layers/shared/types/status-flag'

const props = withDefaults(
  defineProps<{
    projectId: string
    projectName?: string
    /**
     * Why a task cannot be created right now, or null when it can. A REASON
     * rather than a boolean because there are two of them and they differ in
     * kind — a terminal project is final, a paused one is waiting on an action
     * the caller can take — so one shared message would withhold the useful
     * half. The owning page decides; this panel just renders what it is given,
     * which is what keeps it usable by the partner/campaign/contact panels
     * later, each with reasons of their own.
     */
    createBlockedReason?: string | null
  }>(),
  { projectName: undefined, createBlockedReason: null },
)

const tasks = useTasksPanelStore()
const catalogues = useCataloguesStore()
const { formatDateTime } = useAppFormatters()
const { hasPermission } = useMyAccess()

// Quick-create: add a task for this project in place, then refresh the roster.
const canManage = computed(() => hasPermission(srmPerm('tasks', 'manage')))
const showCreate = ref(false)
function onCreated(_task: TaskDetail) {
  tasks.loadForProject(props.projectId)
}

onMounted(() => {
  tasks.loadForProject(props.projectId)
  catalogues.ensureLoaded(['taskStatus'])
})

const statusOptions = computed(() => [ALL_TASK_STATUSES_OPTION, ...catalogues.options('taskStatus')])

// The sentinel stands in for "no restriction" — it cannot be an empty value:
// the select's underlying reka-ui item throws on `''` as soon as the list opens.
const selectedStatus = computed({
  get: () => tasks.query.status ?? ALL_TASK_STATUSES_OPTION.id,
  set: (id: string) => {
    tasks.setStatusFilter(id === ALL_TASK_STATUSES_OPTION.id ? undefined : id)
  },
})

function rowClass(data: TaskListItem) {
  return isMutedStatus(data.status?.id) ? 'opacity-55' : undefined
}

// Server-computed flags, rendered as given. Recomputing `isOverdue` from `dueAt`
// would disagree with the row the server selected whenever the clocks differ.
function flags(t: TaskListItem): StatusFlag[] {
  const out: StatusFlag[] = []
  if (t.isOverdue) out.push({ label: 'Overdue', tone: 'danger' })
  if (t.isBlocked) out.push({ label: 'Blocked', tone: 'warn' })
  return out
}

const columns: AppDataTableColumn[] = [
  { key: 'task', header: 'Task' },
  { key: 'assignee', header: 'Assignee' },
  { key: 'priority', header: 'Priority' },
  { key: 'status', header: 'Status', class: 'whitespace-nowrap', style: 'width: 1%' },
  { key: 'due', header: 'Due', class: 'whitespace-nowrap', style: 'width: 1%' },
]
</script>

<template>
  <div>
    <div class="mb-4 flex flex-wrap items-center justify-between gap-3">
      <p class="text-[13px] font-semibold text-surface-800 dark:text-surface-200">
        {{ tasks.totalCount }} {{ tasks.totalCount === 1 ? 'task' : 'tasks' }}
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
        <!-- Disabled rather than hidden, so the caller learns why instead of
             wondering where the button went. The reason comes from the owning
             page — see the prop. -->
        <AppDisabledReason v-if="canManage" :reason="createBlockedReason">
          <UButton
            label="Create Task"
            icon="i-lucide-plus"
            :disabled="!!createBlockedReason"
            @click="showCreate = true"
          />
        </AppDisabledReason>
      </div>
    </div>

    <TaskCreateModal
      v-model:visible="showCreate"
      :project-id="projectId"
      :project-name="projectName"
      @created="onCreated"
    />

    <AppDataTable
      :value="tasks.items"
      :loading="tasks.loading"
      lazy
      :row-class="rowClass"
      variant="bare"
      data-key="id"
      :columns="columns"
    >
      <template #empty>
        <AppEmptyState
          compact
          icon="i-lucide-square-check"
          title="No tasks"
          :subtitle="tasks.hasStatusFilter
            ? 'No tasks match this status. Choose “All statuses” to see the rest.'
            : 'This project has no tasks on record.'"
        />
      </template>

      <template #task-cell="{ row: data }: { row: TaskListItem }">
        <div class="min-w-0">
          <NuxtLink
            :to="TASK_PAGES.selected(data.id)"
            class="block truncate text-[13px] font-semibold text-primary-600 hover:underline dark:text-primary-400"
          >
            {{ data.title }}
          </NuxtLink>
          <div v-if="data.tags.length" class="mt-1 flex flex-wrap items-center gap-1">
            <span
              v-for="tag in data.tags"
              :key="tag.id"
              class="inline-flex items-center px-1.5 py-0.5 text-[10px] font-medium"
              :class="entity.task"
            >
              {{ tag.name }}
            </span>
          </div>
        </div>
      </template>

      <template #assignee-cell="{ row: data }: { row: TaskListItem }">
        <span
          class="truncate text-[13px]"
          :class="data.assignee ? 'text-surface-600 dark:text-surface-400' : 'text-surface-400'"
        >
          {{ data.assignee?.name ?? '—' }}
        </span>
      </template>

      <template #priority-cell="{ row: data }: { row: TaskListItem }">
        <AppStatusChip v-if="data.priority" :tone="priorityTone(data.priority.id)" :label="data.priority.name" />
        <span v-else class="text-surface-400">—</span>
      </template>

      <template #status-cell="{ row: data }: { row: TaskListItem }">
        <div class="flex items-center gap-1.5">
          <AppStatusChip v-if="data.status" :tone="statusTone(data.status.id)" :label="data.status.name" />
          <AppStatusChip v-for="f in flags(data)" :key="f.label" :tone="f.tone" :label="f.label" />
        </div>
      </template>

      <!-- dueAt carries a real time of day, unlike the date-only fields
           elsewhere in the app — formatDateTime, not formatDate. -->
      <template #due-cell="{ row: data }: { row: TaskListItem }">
        <span
          class="flex items-center gap-1.5 text-[13px] tabular-nums"
          :class="data.isOverdue ? 'text-rose-600 dark:text-rose-400' : 'text-surface-600 dark:text-surface-400'"
        >
          <UIcon name="i-lucide-calendar" class="text-xs" :class="data.isOverdue ? undefined : 'text-surface-400'" />
          {{ formatDateTime(data.dueAt) }}
        </span>
      </template>
    </AppDataTable>

    <AppPaginator
      :rows="tasks.pageSize"
      :total-records="tasks.totalCount"
      :page-number="tasks.query.pageNumber"
      @page="tasks.setPage($event)"
    />
  </div>
</template>
