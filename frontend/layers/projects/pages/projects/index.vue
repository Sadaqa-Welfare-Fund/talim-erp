<script setup lang="ts">
import { useProjectsListStore } from '~~/layers/projects/stores/useProjectsListStore'
import type { Project } from '~~/layers/projects/types/project'
import { priorityTone, statusTone } from '~~/layers/projects/constants/project-status'
import {
  STATUS_OPTIONS,
  fromStatusChoice,
  isClosedStatus,
  type StatusChoice,
} from '~~/layers/projects/composables/useProjectFilterDraft'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { srmReadGuard } from '~~/layers/shared/composables/useSrmAccess'
import { entity } from '~~/layers/shared/theme/tokens'
import type { AppDataTableColumn } from '~~/layers/shared/components/AppDataTable.vue'

definePageMeta({
  title: 'Projects',
  subtitle: 'What each partner is delivering, for which campaign, and whether it is on time',
  layout: 'dashboard',
  middleware: srmReadGuard('projects'),
})

const { hasPermission } = useMyAccess()

type Tone = 'primary' | 'success' | 'warn' | 'danger' | 'info' | 'neutral'

/**
 * The FIRST card is the module's own total, in the MODULE's colour (`accent`).
 * "ALL projects": the endpoint counts every project and ignores every filter,
 * so this figure and the table's total answer different questions.
 *
 * THE STRIP CROSSES TWO UNITS. The first three tiles count PROJECTS;
 * `beneficiaries` counts PEOPLE and `targetQuantity` deliverable UNITS — both
 * SUMS over a column, not counts of records — so each says its unit under the
 * figure. Nothing on this page may relate a count to a sum: the only valid
 * operation across the two is division (a per-project average).
 *
 * `paused` and `delayed` are ORTHOGONAL to status, hence their own tiles.
 * `delayed` moves with the SERVER'S CLOCK and is taken from the endpoint, never
 * recounted from the loaded rows.
 */
type StatCard = { label: string, value: number | string, icon: string, note?: string, tone?: Tone, accent?: string }

/** Digit grouping: a sum is orders of magnitude larger than the counts beside it. */
const grouped = (n: number) => n.toLocaleString('en-US')

const stats = computed<StatCard[]>(() => {
  const s = projects.statistics
  return [
    { label: 'All projects', value: s?.total ?? 0, icon: 'i-lucide-folder', accent: entity.project },
    { label: 'Paused', value: s?.paused ?? 0, icon: 'i-lucide-circle-pause', tone: 'warn' },
    { label: 'Delayed', value: s?.delayed ?? 0, icon: 'i-lucide-triangle-alert', tone: 'danger' },
    { label: 'Beneficiaries', value: grouped(s?.beneficiaries ?? 0), note: 'people', icon: 'i-lucide-users', tone: 'info' },
    { label: 'Target quantity', value: grouped(s?.targetQuantity ?? 0), note: 'units', icon: 'i-lucide-box', tone: 'primary' },
  ]
})

/**
 * Skeletons cover the placeholder zeros, and KEEP covering them if the first
 * load failed — "0 projects" is exactly the wrong thing to assert on the tile a
 * reader checks to ask whether the module is empty. A LATER failure is
 * different: those figures are real, so they stay on screen.
 */
const statsPending = computed(() => projects.statisticsLoading || projects.statistics === null)

const projects = useProjectsListStore()

/**
 * BELOW `md` THE PAGE TAKES ITS PHONE SHAPE, as campaigns do: the figures
 * scroll sideways, the bar keeps the search and one Filters button
 * (`ProjectFiltersSheet`, every status included), and the table gives way to a
 * list — code, title, partner · country, status and the run — that grows with
 * Load more.
 */
const phone = useMediaQuery('(max-width: 767.98px)')

/**
 * The working statuses as segments in the bar. Rejected and Cancelled sit in
 * the popover ("Closed without delivery"); while one filters the list, no
 * segment is pressed — All would claim the list is unfiltered.
 */
const statusChoice = computed<StatusChoice | null>({
  get: () => (isClosedStatus(projects.status) ? null : (projects.status as StatusChoice | null) ?? 'all'),
  set: (choice) => {
    if (choice == null) return
    projects.status = fromStatusChoice(choice)
    projects.applyFilters()
  },
})

// Independent requests: the statistics endpoint takes no parameters, so it
// neither waits for the list nor is constrained by it.
// A filter in the URL wins over the store's defaults, so a dashboard figure or
// a pasted link opens the list already narrowed. Hydrate BEFORE the first fetch.
onMounted(() => {
  projects.hydrateFromQuery(useRoute().query)
  // Load more grows from the top: a page number left by the desktop table
  // would start the phone list in the middle.
  if (phone.value) projects.pageNumber = 1
  projects.fetch()
  projects.fetchStatistics()
})

// ── Search (debounced) ──────────────────────────────────────────────────────
let searchTimer: ReturnType<typeof setTimeout> | undefined
function onSearch(value: string) {
  projects.search = value
  clearTimeout(searchTimer)
  searchTimer = setTimeout(() => projects.applyFilters(), 300)
}
onBeforeUnmount(() => clearTimeout(searchTimer))

// ── Pagination ──────────────────────────────────────────────────────────────
const MIN_PAGE_SIZE = 10
const rowsPerPageOptions = [MIN_PAGE_SIZE, 20, 50]

function onPage(e: { page: number, rows: number }) {
  projects.setPage({ pageNumber: e.page + 1, pageSize: e.rows })
}

/** A module's ink alone, its tint dropped: an icon beside a link, not a chip. */
const inkOf = (classes: string) => classes.split(/\s+/).filter((c) => !/(^|:)bg-/.test(c)).join(' ')
const partnerInk = inkOf(entity.partner)
const campaignInk = inkOf(entity.campaign)

/** Only the priorities worth a glance are marked; Low and Medium stay quiet. */
function markedPriority(p: Project) {
  return p.priority && (p.priority.id === 'High' || p.priority.id === 'Urgent') ? p.priority : null
}

/**
 * FOUR COLUMNS AND A CHEVRON. The code leads: it is what people quote. The
 * manager is left to the project's own page — the partner and the campaign are
 * what the list is read by. Paused and Delayed are read in the run, not as
 * chips beside the status.
 */
const columns: AppDataTableColumn[] = [
  { key: 'project', header: 'Project' },
  { key: 'refs', header: 'Partner · campaign', style: 'width: 15rem' },
  { key: 'run', header: 'Run', style: 'width: 16rem' },
  { key: 'status', header: 'Status', class: 'whitespace-nowrap', style: 'width: 1%' },
  { key: 'open', header: '', class: 'w-10' },
]

/** The whole row opens the project, not only its title. */
function openProject(row: Project) {
  return navigateTo(`/projects/${row.id}`)
}
</script>

<template>
  <section>
    <!-- A phone scrolls the figures sideways, one snap per tile, bleeding to
         the screen edge so the next tile peeks in and says there is more. -->
    <div
      data-testid="projects-stats"
      :data-layout="phone ? 'carousel' : 'grid'"
      :role="phone ? 'region' : undefined"
      :aria-label="phone ? 'Project figures' : undefined"
      class="mb-6"
      :class="phone
        ? '-mx-4 flex snap-x snap-mandatory gap-2 overflow-x-auto px-4 [scrollbar-width:none] [&::-webkit-scrollbar]:hidden'
        : 'grid grid-cols-2 gap-4 md:grid-cols-3 xl:grid-cols-5'"
    >
      <AppStatCard
        v-for="stat in stats"
        :key="stat.label"
        :label="stat.label"
        :value="stat.value"
        :note="stat.note"
        :icon="stat.icon"
        :tone="stat.tone"
        :accent="stat.accent"
        :loading="statsPending"
        :failed="!!projects.statisticsError"
        variant="vertical"
        :class="phone ? 'w-36 shrink-0 snap-start' : undefined"
      />
    </div>

    <!-- New project: a labelled button over the list, or on a phone the "+"
         in the green topbar. -->
    <AppActionBar v-if="hasPermission(srmPerm('projects', 'manage'))" v-slot="{ docked }" dock="app-topbar-actions">
      <UButton
        v-if="docked"
        icon="i-lucide-plus"
        aria-label="New project"
        size="lg"
        class="topbar-action"
        @click="navigateTo('/projects/new')"
      />
      <div v-else class="mb-6 flex justify-end">
        <UButton label="New Project" icon="i-lucide-plus" @click="navigateTo('/projects/new')" />
      </div>
    </AppActionBar>

    <AppCard flush>
      <!-- THE BAR HOLDS THE SEARCH AND THE WORKING STATUSES. Priority, country,
           type, the run window, tags and the closed statuses sit in the
           popover. -->
      <AppFilterBar
        data-testid="projects-filter-bar"
        :search="projects.search"
        search-placeholder="Search code or title…"
        :has-active-filters="projects.hasActiveFilters"
        :search-size="phone ? 'xl' : 'sm'"
        @update:search="onSearch"
        @reset="projects.resetFilters()"
      >
        <ProjectFiltersSheet v-if="phone" />
        <template v-else>
          <AppSelectButton
            v-model="statusChoice"
            :options="STATUS_OPTIONS"
            option-label="label"
            option-value="value"
            :allow-empty="false"
            aria-label="Status"
          />
          <div class="ml-auto">
            <ProjectFilters />
          </div>
        </template>
      </AppFilterBar>

      <!-- PHONE: the whole row opens the project through its title, stretched
           over the row. Load more instead of pages. -->
      <template v-if="phone">
        <div v-if="!projects.items.length" class="py-2">
          <div v-if="projects.loading" class="flex flex-col" aria-busy="true">
            <USkeleton v-for="n in 6" :key="n" class="mx-4 my-3 h-16" />
          </div>
          <ProjectsListEmpty v-else />
        </div>
        <template v-else>
          <ul>
            <li
              v-for="p in projects.items"
              :key="p.id"
              data-testid="projects-phone-row"
              class="relative flex flex-col gap-2 border-b border-surface-100 px-4 py-3 has-[[data-test=project-open]:active]:bg-primary-50 has-[[data-test=project-open]:focus-visible]:outline-2 has-[[data-test=project-open]:focus-visible]:-outline-offset-2 has-[[data-test=project-open]:focus-visible]:outline-primary-600 dark:border-surface-800"
            >
              <div class="flex min-w-0 items-start gap-3">
                <span class="flex min-w-0 flex-1 flex-col gap-0.5">
                  <span class="flex min-w-0 items-center gap-1.5">
                    <span data-test="project-code" class="truncate font-mono text-xs font-medium text-surface-500 dark:text-surface-400">{{ p.code }}</span>
                    <AppStatusChip
                      v-if="markedPriority(p)"
                      data-test="project-priority"
                      :tone="priorityTone(p.priority?.id)"
                      :label="markedPriority(p)!.name"
                      class="shrink-0"
                    />
                  </span>
                  <NuxtLink
                    :to="`/projects/${p.id}`"
                    data-test="project-open"
                    class="truncate text-[15px] font-semibold text-surface-900 outline-none after:absolute after:inset-0 dark:text-surface-50"
                  >{{ p.title }}</NuxtLink>
                  <span class="truncate text-[13px] text-surface-500 dark:text-surface-400">
                    {{ p.partner.name }}<template v-if="p.country"> · {{ p.country.name }}</template>
                  </span>
                </span>
                <AppStatusChip v-if="p.status" :tone="statusTone(p.status.id)" :label="p.status.name" class="shrink-0" />
              </div>
              <ProjectRun :project="p" />
            </li>
          </ul>
          <div class="flex flex-col items-center gap-2 px-4 py-4">
            <UButton
              v-if="projects.hasMore"
              data-testid="projects-load-more"
              color="neutral"
              variant="outline"
              size="lg"
              block
              label="Load more"
              :loading="projects.loadingMore"
              @click="projects.loadMore()"
            />
            <span data-testid="projects-phone-count" class="text-xs tabular-nums text-surface-500 dark:text-surface-400">
              Showing {{ projects.items.length }} of {{ projects.totalCount }} projects
            </span>
          </div>
        </template>
      </template>

      <AppDataTable
        v-else
        :value="projects.items"
        :loading="projects.loading"
        lazy
        :paginator="projects.totalCount > MIN_PAGE_SIZE"
        :total-records="projects.totalCount"
        :rows="projects.pageSize"
        :rows-per-page-options="rowsPerPageOptions"
        data-key="id"
        variant="flush"
        :columns="columns"
        row-hover
        @page="onPage"
        @row-click="openProject($event.data as Project)"
      >
        <template #empty>
          <ProjectsListEmpty />
        </template>

        <!-- No width: it absorbs whatever the others leave. The code leads,
             the country and a high or urgent priority beside it. -->
        <template #project-cell="{ row: data }: { row: Project }">
          <div data-test="project-cell" class="flex min-w-0 flex-col gap-1">
            <span class="flex min-w-0 items-center gap-2">
              <span data-test="project-code" class="whitespace-nowrap font-mono text-xs font-medium text-surface-600 dark:text-surface-400">{{ data.code }}</span>
              <span v-if="data.country" class="truncate text-xs text-surface-500 dark:text-surface-400">· {{ data.country.name }}</span>
              <AppStatusChip
                v-if="markedPriority(data)"
                data-test="project-priority"
                :tone="priorityTone(data.priority?.id)"
                :label="markedPriority(data)!.name"
                class="shrink-0"
              />
            </span>
            <!-- Still a real link: keyboard focus, middle-click and copy-link
                 keep working. The row click is the pointer shortcut. -->
            <NuxtLink
              :to="`/projects/${data.id}`"
              class="block truncate text-[15px] font-semibold text-surface-900 hover:underline dark:text-surface-50"
              @click.stop
            >{{ data.title }}</NuxtLink>
          </div>
        </template>

        <!-- Their own links: they open the partner and the campaign, not the
             project, so they stop the row click. -->
        <template #refs-cell="{ row: data }: { row: Project }">
          <div class="flex min-w-0 flex-col gap-1">
            <NuxtLink
              :to="`/partners/${data.partner.id}`"
              data-test="project-partner"
              class="flex min-w-0 items-center gap-1.5 text-[13px] font-medium text-surface-800 hover:underline dark:text-surface-200"
              @click.stop
            >
              <UIcon name="i-lucide-building-2" class="size-3.5 shrink-0" :class="partnerInk" aria-hidden="true" />
              <span class="truncate">{{ data.partner.name }}</span>
            </NuxtLink>
            <NuxtLink
              v-if="data.campaign"
              :to="`/campaigns/${data.campaign.id}`"
              data-test="project-campaign"
              class="flex min-w-0 items-center gap-1.5 text-[13px] text-surface-500 hover:underline dark:text-surface-400"
              @click.stop
            >
              <UIcon name="i-lucide-megaphone" class="size-3.5 shrink-0" :class="campaignInk" aria-hidden="true" />
              <span class="truncate">{{ data.campaign.name }}</span>
            </NuxtLink>
          </div>
        </template>

        <template #run-cell="{ row: data }: { row: Project }">
          <ProjectRun :project="data" />
        </template>

        <template #status-cell="{ row: data }: { row: Project }">
          <AppStatusChip
            v-if="data.status"
            data-test="project-status"
            :tone="statusTone(data.status.id)"
            :label="data.status.name"
          />
        </template>

        <template #open-cell>
          <UIcon name="i-lucide-chevron-right" class="block text-base text-surface-400" />
        </template>
      </AppDataTable>
    </AppCard>
  </section>
</template>
