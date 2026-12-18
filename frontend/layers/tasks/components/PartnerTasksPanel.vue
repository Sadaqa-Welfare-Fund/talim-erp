<script setup lang="ts">
/**
 * PartnerTasksPanel — a partner's tasks, as a paged roster. The fourth and last
 * sibling, scoped by partner (`useTasksPanelStore.loadForPartner`).
 *
 * NO "Related to" COLUMN. Every row here belongs to the partner on screen.
 *
 * Cancelled rows are dimmed, never removed. The create trigger opens the SHARED
 * modal with the partner locked, and is disabled — with a tooltip — when the
 * partner is Suspended or Archived, reusing the `writable` computed the page
 * already hands to its contacts and projects panels.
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
    partnerId: string
    partnerName?: string
    /**
     * Why a task cannot be created right now, or null when it can. The owning
     * page decides and words it; this panel just renders what it is given — the
     * same contract its siblings take. The partner page already computes this
     * rule as `writable` for its other create triggers, so there is no predicate
     * to add — it just gets worded.
     */
    createBlockedReason?: string | null
  }>(),
  { partnerName: undefined, createBlockedReason: null },
)

const tasks = useTasksPanelStore()
const catalogues = useCataloguesStore()
const { formatDateTime } = useAppFormatters()
const { hasPermission } = useMyAccess()

// Below md the roster is a list of tappable rows, as on the partners list.
const phone = useMediaQuery('(max-width: 767.98px)')

/** The whole row opens the task, not only its title. */
function openTask(data: TaskListItem) {
  return navigateTo(TASK_PAGES.selected(data.id))
}

const emptySubtitle = computed(() => tasks.hasStatusFilter
  ? 'No tasks match this status. Choose “All statuses” to see the rest.'
  : 'This partner has no tasks on record.')

// Quick-create: add a task for this partner in place, then refresh the roster.
const canManage = computed(() => hasPermission(srmPerm('tasks', 'manage')))
const showCreate = ref(false)
function onCreated(_task: TaskDetail) {
  tasks.loadForPartner(props.partnerId)
}

onMounted(() => {
  tasks.loadForPartner(props.partnerId)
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
      <div class="flex w-full items-center gap-2 sm:w-auto">
        <USelect
          v-model="selectedStatus"
          :items="statusOptions"
          label-key="name"
          value-key="id"
          :size="phone ? 'lg' : 'sm'"
          class="min-w-0 flex-1 sm:w-48 sm:flex-none"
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
      :partner-id="partnerId"
      :partner-name="partnerName"
      @created="onCreated"
    />

    <!-- PHONE: one row per task, the whole row a link. Title leads; status
         and flags, then who has it and when it is due, underneath. -->
    <template v-if="phone">
      <div v-if="!tasks.items.length">
        <div v-if="tasks.loading" class="flex flex-col" aria-busy="true">
          <USkeleton v-for="n in 3" :key="n" class="my-2 h-14" />
        </div>
        <AppEmptyState v-else compact icon="i-lucide-square-check" title="No tasks" :subtitle="emptySubtitle" />
      </div>
      <ul v-else class="border-t border-surface-100 dark:border-surface-800">
        <li v-for="t in tasks.items" :key="t.id">
          <NuxtLink
            :to="TASK_PAGES.selected(t.id)"
            data-testid="task-phone-row"
            :aria-label="`Open ${t.title}`"
            class="flex min-h-16 items-center gap-3 border-b border-surface-100 py-2.5 active:bg-primary-50 focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-primary-600 dark:border-surface-800 dark:active:bg-primary-950"
            :class="rowClass(t)"
          >
            <span class="flex min-w-0 flex-1 flex-col gap-1">
              <span class="truncate text-[15px] font-semibold text-surface-900 dark:text-surface-50">{{ t.title }}</span>
              <span class="flex flex-wrap items-center gap-1.5">
                <AppStatusChip v-if="t.status" :tone="statusTone(t.status.id)" :label="t.status.name" />
                <AppStatusChip v-for="f in flags(t)" :key="f.label" :tone="f.tone" :label="f.label" />
                <AppStatusChip v-if="t.priority" :tone="priorityTone(t.priority.id)" :label="t.priority.name" />
              </span>
              <span class="flex min-w-0 items-center gap-1 text-xs text-surface-500 dark:text-surface-400">
                <UIcon name="i-lucide-user" class="size-3 shrink-0 text-surface-400" aria-hidden="true" />
                <span class="truncate">{{ t.assignee?.name ?? 'Unassigned' }}</span>
                <span aria-hidden="true">·</span>
                <span
                  class="shrink-0 tabular-nums"
                  :class="t.isOverdue ? 'text-rose-600 dark:text-rose-400' : undefined"
                >Due {{ formatDateTime(t.dueAt) }}</span>
              </span>
            </span>
            <UIcon name="i-lucide-chevron-right" class="size-4 shrink-0 text-surface-300" aria-hidden="true" />
          </NuxtLink>
        </li>
      </ul>
    </template>

    <AppDataTable
      v-else
      :value="tasks.items"
      :loading="tasks.loading"
      lazy
      :row-class="rowClass"
      variant="bare"
      data-key="id"
      :columns="columns"
      row-hover
      @row-click="openTask($event.data as TaskListItem)"
    >
      <template #empty>
        <AppEmptyState compact icon="i-lucide-square-check" title="No tasks" :subtitle="emptySubtitle" />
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
