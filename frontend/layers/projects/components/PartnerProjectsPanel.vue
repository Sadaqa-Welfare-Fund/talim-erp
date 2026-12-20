<script setup lang="ts">
/**
 * PartnerProjectsPanel — a partner's projects, as a paged roster.
 *
 * Same shape as PartnerContactsPanel: a table, server-side paging, one filter.
 * Two things are specific to projects and worth knowing before editing:
 *
 * 1. Cancelled and Rejected rows are DIMMED, never removed. The endpoint's
 *    `status` filter takes one positive value and cannot express "everything
 *    except these two", and excluding them here would strip rows from a page the
 *    server already counted — leaving the total and the paginator disagreeing
 *    with the screen.
 *
 * 2. A null `endDate` with `isOngoing` is not a missing value. It reads
 *    "Ongoing", because an em dash would say "we don't know" when the record
 *    says "there is no end date yet".
 */
import type { Project, ProjectDetail } from '~~/layers/projects/types/project'
import { useProjectsStore } from '~~/layers/projects/stores/useProjectsStore'
import { statusTone, priorityTone, isMutedStatus, ALL_STATUSES_OPTION } from '~~/layers/projects/constants/project-status'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import type { AppDataTableColumn } from '~~/layers/shared/components/AppDataTable.vue'

const props = defineProps<{
  partnerId: string
  partnerName: string
  writable: boolean
  /**
   * Whether this partner may take a new project: Active AND approved for new
   * projects. Distinct from `writable` — a Draft partner is writable (its
   * profile can still be edited) but is not yet usable on projects. The backend
   * enforces the same rule; this only explains it before the user tries.
   */
  assignable: boolean
}>()

const projects = useProjectsStore()
const catalogues = useCataloguesStore()
const { formatDate } = useAppFormatters()
const { hasPermission } = useMyAccess()

// Below md the roster is a list of tappable rows, as on the partners list.
const phone = useMediaQuery('(max-width: 767.98px)')

/** The whole row opens the project, not only its title. */
function openProject(data: Project) {
  return navigateTo(`/projects/${data.id}`)
}

const emptySubtitle = computed(() => projects.hasStatusFilter
  ? 'No projects match this status. Choose “All statuses” to see the rest.'
  : 'This partner has no projects on record.')

// Quick-create: add a project for this partner in place, then refresh the roster
// (rather than navigate). Gated the same as `/projects/new`.
const canManage = computed(() => hasPermission(srmPerm('projects', 'manage')))
const showCreate = ref(false)

// Why Create is unavailable, or undefined when it is available. `writable` is
// checked first: a suspended or archived partner's reason is its state, not the
// onboarding it may also be missing.
const createBlockedReason = computed(() => {
  if (!props.writable) return 'Suspended or archived partners cannot take new projects'
  if (!props.assignable) return 'Only active partners approved for new projects can take new projects'
  return undefined
})

function onCreated(_project: ProjectDetail) {
  projects.loadFor(props.partnerId)
}

// The tab strip is lazy, so this component mounts each time the tab is opened —
// which is what keeps the roster current after a project changes elsewhere.
onMounted(() => {
  projects.loadFor(props.partnerId)
  // Cached and deduplicated by the store, so this costs one request the first
  // time any consumer needs it.
  catalogues.ensureLoaded(['projectStatus'])
})

/**
 * Options come from the catalogue rather than a list held here. That is not
 * only tidiness: the endpoint filters on the enum NAME, and an enum-backed
 * catalogue item's `id` IS that name — so one source supplies both the label and
 * a filter value the backend accepts. A hardcoded list would be two things to
 * keep in sync with the backend instead of none.
 */
/**
 * The no-restriction choice, and the one the tab opens on. Nobody opening a
 * partner's Projects tab wants projects hidden before they asked, so "All
 * statuses" is the resting state rather than a status the panel picks.
 *
 * It sits first in the list and is always present, including before the
 * catalogue resolves — so the control never renders blank while loading. Its id
 * is a non-empty sentinel because reka's Select refuses `''`; see the constant.
 */
const statusOptions = computed(() => [ALL_STATUSES_OPTION, ...catalogues.options('projectStatus')])

/**
 * The sentinel is a display concern and stops at this boundary: the store keeps
 * holding `undefined` for "no restriction", so nothing about how the control
 * renders reaches the query string. That matters — the endpoint 400s on a status
 * it cannot parse rather than ignoring it.
 */
const selectedStatus = computed({
  get: () => projects.query.status ?? ALL_STATUSES_OPTION.id,
  set: (id: string) => {
    projects.setStatusFilter(id === ALL_STATUSES_OPTION.id ? undefined : id)
  },
})

// Dimming reinforces the status chip; it never carries the meaning alone.
function rowClass(data: Project) {
  return isMutedStatus(data.status?.id) ? 'opacity-55' : undefined
}

/** The end of a project's period: a date, an open end, or genuinely unknown. */
function periodEnd(p: Project): string {
  if (p.endDate) return formatDate(p.endDate)
  return p.isOngoing ? 'Ongoing' : '—'
}

const columns: AppDataTableColumn[] = [
  { key: 'project', header: 'Project' },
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
        <UTooltip v-if="canManage" :text="createBlockedReason" :content="{ side: 'top' }">
          <UButton
            label="Create Project"
            icon="i-lucide-plus"
            :disabled="!!createBlockedReason"
            @click="showCreate = true"
          />
        </UTooltip>
      </div>
    </div>

    <ProjectCreateModal
      v-model:visible="showCreate"
      :partner-id="partnerId"
      :partner-name="partnerName"
      @created="onCreated"
    />

    <!-- PHONE: one row per project, the whole row a link. Code and title
         lead; status, then the period, underneath. -->
    <template v-if="phone">
      <div v-if="!projects.items.length">
        <div v-if="projects.loading" class="flex flex-col" aria-busy="true">
          <USkeleton v-for="n in 3" :key="n" class="my-2 h-14" />
        </div>
        <AppEmptyState v-else compact icon="i-lucide-folder" title="No projects" :subtitle="emptySubtitle" />
      </div>
      <ul v-else class="border-t border-surface-100 dark:border-surface-800">
        <li v-for="p in projects.items" :key="p.id">
          <NuxtLink
            :to="`/projects/${p.id}`"
            data-testid="project-phone-row"
            :aria-label="`Open ${p.title}`"
            class="flex min-h-16 items-center gap-3 border-b border-surface-100 py-2.5 active:bg-primary-50 focus-visible:outline-2 focus-visible:-outline-offset-2 focus-visible:outline-primary-600 dark:border-surface-800 dark:active:bg-primary-950"
            :class="rowClass(p)"
          >
            <span class="flex min-w-0 flex-1 flex-col gap-1">
              <span class="font-mono text-[10px] tracking-tight text-surface-400">{{ p.code }}</span>
              <span class="truncate text-[15px] font-semibold text-surface-900 dark:text-surface-50">{{ p.title }}</span>
              <span class="flex flex-wrap items-center gap-1.5">
                <AppStatusChip v-if="p.status" :tone="statusTone(p.status.id)" :label="p.status.name" />
                <AppStatusChip v-if="p.isPaused" tone="warn" label="Paused" />
                <AppStatusChip v-if="p.isDelayed" tone="danger" label="Delayed" />
                <AppStatusChip v-if="p.priority" :tone="priorityTone(p.priority.id)" :label="p.priority.name" />
              </span>
              <span class="flex min-w-0 items-center gap-1 text-xs tabular-nums text-surface-500 dark:text-surface-400">
                <UIcon name="i-lucide-calendar" class="size-3 shrink-0 text-surface-400" aria-hidden="true" />
                <span class="truncate">{{ p.startDate ? formatDate(p.startDate) : '—' }} → {{ periodEnd(p) }}</span>
              </span>
            </span>
            <UIcon name="i-lucide-chevron-right" class="size-4 shrink-0 text-surface-300" aria-hidden="true" />
          </NuxtLink>
        </li>
      </ul>
    </template>

    <AppDataTable
      v-else
      :value="projects.items"
      :loading="projects.loading"
      lazy
      :row-class="rowClass"
      variant="bare"
      data-key="id"
      :columns="columns"
      row-hover
      @row-click="openProject($event.data as Project)"
    >
      <template #empty>
        <AppEmptyState compact icon="i-lucide-folder" title="No projects" :subtitle="emptySubtitle" />
      </template>

      <!-- No sortable columns: the endpoint orders by code ascending and takes
           no sort parameter, so a header control could only reorder the current
           page and would misrepresent the whole result set. -->
      <template #project-cell="{ row: data }: { row: Project }">
        <div class="min-w-0">
          <!-- The code is the row's real identifier — it is what people quote
               out loud. The title is its description, and the link to the
               project. -->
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
          <!-- Paused and delayed modify a status rather than replacing it: a
               delayed Draft is not a paused Draft. -->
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
