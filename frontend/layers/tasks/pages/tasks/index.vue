<script setup lang="ts">
import AppFailedState from '~~/layers/shared/components/AppFailedState.vue'
import { OPEN_STATUS, useTasksListStore, type TaskStatKey } from '~~/layers/tasks/stores/useTasksListStore'
import { statusTone } from '~~/layers/tasks/constants/task-status'
import { TASK_PAGES } from '~~/layers/tasks/constants/task-routes'
import { useTaskSelection } from '~~/layers/tasks/composables/useTaskSelection'
import { srmReadGuard } from '~~/layers/shared/composables/useSrmAccess'
import { srmPerm } from '~~/layers/shared/constants/srm-permissions'
import { entity } from '~~/layers/shared/theme/tokens'

/**
 * /tasks — the list and the selected task on ONE screen. A task holds little,
 * so a page per task cost a load and lost the list; the queue is read here,
 * worked from the pane, and the next task is already beside it.
 *
 * The list opens on the caller's OWN queue (`scope: 'mine'`) and on the tasks
 * still to do (status "Open" = Pending or In progress, sent as `liveOnly`),
 * grouped by due date. Any other status lists flat.
 *
 * SELECTION is `?task={id}`, written with replace (`useTaskSelection` owns the
 * rules); `/tasks/{id}` redirects here. After an action in the pane the list
 * and the figures are read again, and a task that left the list hands its
 * place to the row now there, so staff work down the queue.
 *
 * BELOW `lg` the list stands alone and the task opens in a bottom sheet — on a
 * pick or a link, never on the first row's auto-selection, which would bury the
 * list under a sheet nobody asked for. Back closes it; the selection stays.
 * BELOW `md` the filters fold into one sheet (`TaskFiltersSheet`) and New Task
 * docks at the bottom of the shell (`AppActionBar`).
 */
definePageMeta({
  title: 'Tasks',
  subtitle: 'Work assigned across partners, campaigns, projects and contacts',
  layout: 'dashboard',
  middleware: srmReadGuard('tasks'),
})

const { formatDate } = useAppFormatters()
const { hasPermission } = useMyAccess()

// Create opens a DIALOG, not a page. A task attaches to one of four kinds of
// record, and a create page would have to reproduce that choice — a second
// implementation to keep in step, which is the obligation `ProjectCreateModal`
// carries against `ProjectForm.vue`. There is deliberately no `/tasks/new`.
const canManage = computed(() => hasPermission(srmPerm('tasks', 'manage')))
const showCreate = ref(false)

type Tone = 'primary' | 'success' | 'warn' | 'danger' | 'info' | 'neutral'

/**
 * The FIRST card is the module's own total, and its icon carries the MODULE's
 * colour (`accent`, from the `entity` palette) rather than a semantic tone —
 * every list page names its own total in the hue the chips and the detail
 * header already use for it. The rest of the strip stays semantic: `tone`
 * inks the figure only for act-on-me counts.
 *
 * THESE FIGURES ARE ORGANISATION-WIDE AND THE LIST IS NOT. Every other module's
 * strip diverges from its table only after the reader filters; this list OPENS
 * on `scope: 'mine'`, so 480 sits above a dozen rows with no filter visibly
 * active. A tile label cannot carry that — the reader made no choice to which
 * the gap can be attributed — so the statement above the strip does, and it
 * stays there whatever the scope control says.
 *
 * BLOCKED AND OVERDUE OVERLAP, and that is the point. A task that is both is
 * counted in both tiles: it is the most urgent item on the board, not a double
 * count to correct. Nothing here may sum, stack, or relate them.
 *
 * Note the deliberate asymmetry with projects, which must not be "harmonised":
 * `Task.overdue` INCLUDES blocked tasks (an impediment nobody chose leaves the
 * obligation standing) while `Project.delayed` EXCLUDES paused ones (a pause is
 * a decision to stop the clock).
 *
 * Pending and In Progress are a PARTIAL read of `byStatus`. Completed and
 * Cancelled are the past, and a strip answering "what needs attention" does not
 * carry them — `total` already accounts for them, so nothing is hidden.
 *
 * EACH TILE IS A TOGGLE that lists what it counts (`tasks.applyStat`): the
 * whole organisation, every status unless the tile is one, nothing else
 * narrowing — so the row count matches the figure. The pressed tile resets.
 *
 * `byPriority`, `byType`, `byOwnerKind` and the `withTag` tally are not
 * rendered. If any of them lands here later: a tag named "Urgent" is not
 * `byPriority[Urgent]` — different figures, same word.
 */
/**
 * Explicitly annotated rather than `as const satisfies`. That idiom gives each
 * element its own literal type, so on a HETEROGENEOUS array — one card with
 * `accent`, four with `tone` — the union has neither property on every member
 * and `stat.tone` stops compiling. One shared type with both optional is what
 * the template actually needs.
 */
type StatCard = { key: TaskStatKey, label: string, value: number, icon: string, tone?: Tone, accent?: string }

/**
 * `byStatus` is a CLOSED axis: all four members arrive, zeros included, so a
 * lookup miss means the enum gained a member rather than that the count is
 * zero. `?? 0` is the render fallback for that case.
 */
function statusCount(id: string): number {
  return tasks.statistics?.byStatus.find((b) => b.id === id)?.count ?? 0
}

const stats = computed<StatCard[]>(() => {
  const s = tasks.statistics
  return [
    { key: 'all', label: 'All Tasks', value: s?.total ?? 0, icon: 'i-lucide-square-check', accent: entity.task },
    { key: 'blocked', label: 'Blocked', value: s?.blocked ?? 0, icon: 'i-lucide-ban', tone: 'danger' },
    { key: 'overdue', label: 'Overdue', value: s?.overdue ?? 0, icon: 'i-lucide-triangle-alert', tone: 'warn' },
    { key: 'Pending', label: 'Pending', value: statusCount('Pending'), icon: 'i-lucide-clock', tone: statusTone('Pending') },
    { key: 'InProgress', label: 'In Progress', value: statusCount('InProgress'), icon: 'i-lucide-loader-circle', tone: statusTone('InProgress') },
  ]
})

/**
 * Skeletons cover the placeholder zeros, and KEEP covering them if the first
 * load failed — "0 overdue" is exactly the wrong thing to assert on a board.
 * A LATER failure is different: those figures are real, so they stay on screen.
 */
const statsPending = computed(() => tasks.statisticsLoading || tasks.statistics === null)

const tasks = useTasksListStore()
const cat = useCataloguesStore()
const route = useRoute()

// The caller's LOCAL user id — what `assigneeUserIds` takes. Null when the
// account is not mirrored locally, which is the one case the scope cannot
// express, so the tabs hide rather than sending a malformed filter.
const { id: myUserId } = useMyAccess()
const canScope = computed(() => myUserId.value != null)

// Scope: both states are named tabs and one is always selected — resting on
// "All tasks" is a choice, not the absence of one.
const scopeTabs = [
  { label: 'Assigned to me', value: 'mine' },
  { label: 'All tasks', value: 'all' },
]

function setScope(scope: string | number) {
  if (scope !== 'mine' && scope !== 'all') return
  if (tasks.scope === scope) return
  tasks.scope = scope
  void tasks.applyFilters()
}

// "Open" ahead of the catalogue statuses. Clearing the select is every status.
const statusOptions = computed(() => [{ id: OPEN_STATUS, name: 'Open' }, ...cat.options('taskStatus')])

/** Due-date groups say something only about live tasks. */
const grouped = computed(() => [OPEN_STATUS, 'Pending', 'InProgress'].includes(tasks.status ?? ''))

// ── Selection ───────────────────────────────────────────────────────────────
const queryTask = () => (typeof route.query.task === 'string' && route.query.task ? route.query.task : null)

/** The URL says which task is open — replaced, keeping whatever else is there. */
function writeUrl(id: string | null) {
  if (route.path !== TASK_PAGES.list || queryTask() === id) return
  const { task: _dropped, ...rest } = route.query
  void navigateTo({ query: id ? { ...rest, task: id } : rest }, { replace: true })
}

const selection = useTaskSelection({ items: toRef(tasks, 'items'), write: writeUrl })
const selectedId = selection.selectedId

// ── Narrow screens ──────────────────────────────────────────────────────────
const narrow = useMediaQuery('(max-width: 1023.98px)')
const phone = useMediaQuery('(max-width: 767.98px)')

/** The reader asked for a task (a pick, a link, a create) — the sheet may show it. */
const detailOpen = ref(false)
const sheetOpen = computed({
  get: () => narrow.value && detailOpen.value && Boolean(selectedId.value),
  set: (open) => { if (!open) detailOpen.value = false },
})

function pick(id: string) {
  selection.select(id)
  detailOpen.value = true
}

function openLinked(id: string) {
  selection.openLinked(id)
  detailOpen.value = true
}

/** "3 of 41" — the selected row's place across pages; none for a linked task off the page. */
const position = computed(() => {
  const index = tasks.items.findIndex((i) => i.id === selectedId.value)
  if (index < 0) return null
  return `${(tasks.pageNumber - 1) * tasks.pageSize + index + 1} of ${tasks.totalCount}`
})

watch(() => route.query.task, () => {
  const linked = queryTask()
  if (linked && linked !== selectedId.value) openLinked(linked)
})

onMounted(() => {
  // A caller with no local id can only ever see the unscoped list.
  if (!canScope.value) tasks.scope = 'all'
  // A filter in the URL wins over the defaults above, including `scope`.
  tasks.hydrateFromQuery(route.query)
  const linked = queryTask()
  if (linked) openLinked(linked)
  tasks.fetch()
  // Independent of the list and of `scope`: the endpoint takes no parameters.
  tasks.fetchStatistics()
  // Only what the core-row selects bind. TaskFilters loads its own.
  cat.ensureLoaded(['taskStatus', 'taskPriority'])
})

/** The selected task changed (a move, a block): its row and the figures follow. */
function onChanged() {
  selection.beforeRefresh()
  void tasks.fetch()
  void tasks.fetchStatistics()
}

/**
 * A new task is opened, and the list re-read with the caller's filters INTACT —
 * it may fall outside them, and then stays open as a linked task. Silently
 * widening someone's filters to reveal a row would be the larger surprise.
 */
function onCreated(task?: { id: string }) {
  if (task?.id) openLinked(task.id)
  void tasks.fetch()
  void tasks.fetchStatistics()
}

const twoPanes = computed(() => Boolean(tasks.items.length || selectedId.value))

// ── Search (debounced) ──────────────────────────────────────────────────────
let searchTimer: ReturnType<typeof setTimeout> | undefined
function onSearch(value: string) {
  tasks.search = value
  clearTimeout(searchTimer)
  searchTimer = setTimeout(() => tasks.applyFilters(), 300)
}
onBeforeUnmount(() => clearTimeout(searchTimer))

function onFilterChange() {
  tasks.applyFilters()
}

// ── Active-filter chips (advanced filters only). One chip PER selected value so
// the whole selection is visible rather than collapsed to a count; the group
// label prefixes only the first of each group.
//
// The row deliberately does NOT distinguish types (OR) from tags (AND) — both
// render as a run of chips. That rule is carried by the tag control's caption
// inside the popover, which is the only place either is stated. ─────────────
interface FilterChip {
  key: string
  prefix?: string
  label: string
  remove: () => void
}

const chips = computed<FilterChip[]>(() => {
  const out: FilterChip[] = []
  tasks.taskTypeIds.forEach((id, i) => {
    out.push({
      key: `type:${id}`,
      prefix: i === 0 ? 'Type' : undefined,
      label: cat.resolve('taskType', id),
      remove: () => {
        tasks.taskTypeIds = tasks.taskTypeIds.filter((x) => x !== id)
        tasks.applyFilters()
      },
    })
  })
  tasks.tagIds.forEach((id, i) => {
    out.push({
      key: `tag:${id}`,
      prefix: i === 0 ? 'Tag' : undefined,
      label: cat.resolve('tag', id),
      remove: () => {
        tasks.tagIds = tasks.tagIds.filter((x) => x !== id)
        tasks.applyFilters()
      },
    })
  })
  if (tasks.blocked !== undefined) {
    out.push({
      key: 'blocked',
      label: tasks.blocked ? 'Blocked' : 'Not blocked',
      remove: () => { tasks.blocked = undefined; tasks.applyFilters() },
    })
  }
  if (tasks.overdueOnly) {
    out.push({
      key: 'overdue',
      label: 'Overdue only',
      remove: () => { tasks.overdueOnly = false; tasks.applyFilters() },
    })
  }
  if (tasks.dueFrom) {
    out.push({
      key: 'dueFrom',
      prefix: 'Due from',
      label: formatDate(tasks.dueFrom),
      remove: () => { tasks.dueFrom = null; tasks.applyFilters() },
    })
  }
  if (tasks.dueTo) {
    out.push({
      key: 'dueTo',
      prefix: 'Due to',
      label: formatDate(tasks.dueTo),
      remove: () => { tasks.dueTo = null; tasks.applyFilters() },
    })
  }
  return out
})

function onPage(e: { page: number, rows: number }) {
  void tasks.setPage({ pageNumber: e.page + 1, pageSize: e.rows })
}
</script>

<template>
  <section class="flex flex-col gap-4">
    <div class="flex flex-wrap items-end justify-between gap-4">
      <UTabs
        v-if="canScope"
        data-test="tasks-scope-tabs"
        aria-label="Whose tasks"
        :model-value="tasks.scope"
        :items="scopeTabs"
        :content="false"
        variant="link"
        @update:model-value="setScope"
      />
      <span v-else />
      <!-- Beside the tabs on a wider screen; docked at the bottom on a phone. -->
      <AppActionBar v-if="canManage" v-slot="{ docked }">
        <UButton
          v-if="docked"
          label="New Task"
          icon="i-lucide-plus"
          size="xl"
          block
          @click="showCreate = true"
        />
        <UButton v-else label="New Task" icon="i-lucide-plus" @click="showCreate = true" />
      </AppActionBar>
    </div>

    <!-- No owner props — the modal opens UNLOCKED and asks what the task
         attaches to. The panels pass an owner and get the locked banner. -->
    <TaskCreateModal v-model:visible="showCreate" @created="onCreated" />

    <div>
      <!--
        The list below opens on the caller's own queue while these count the
        whole organisation, so the gap shows up before the reader touches a
        control — hence a sentence, outside the tiles.
      -->
      <p class="mb-2 text-2xs text-surface-400">
        Across all tasks — the list below opens on your queue
      </p>
      <div class="grid grid-cols-2 gap-4 md:grid-cols-3 xl:grid-cols-5">
        <AppStatCard
          v-for="stat in stats"
          :key="stat.key"
          data-test="tasks-stat"
          :label="stat.label"
          :value="stat.value"
          :icon="stat.icon"
          :tone="stat.tone"
          :accent="stat.accent"
          :loading="statsPending"
          :failed="!!tasks.statisticsError"
          :pressed="tasks.activeStat === stat.key"
          variant="vertical"
          @click="tasks.applyStat(stat.key)"
        />
      </div>
    </div>

    <AppCard flush>
      <AppFilterBar
        :search="tasks.search"
        search-placeholder="Search title…"
        :has-active-filters="tasks.hasActiveFilters"
        @update:search="onSearch"
        @reset="tasks.resetFilters()"
      >
        <TaskFiltersSheet v-if="phone" />
        <template v-else>
          <USelectMenu
            v-model="tasks.status"
            :items="statusOptions"
            label-key="name"
            value-key="id"
            placeholder="All statuses"
            size="sm"
            clear
            :search-input="false"
            class="w-40"
            aria-label="Status"
            @update:model-value="onFilterChange"
          />
          <USelectMenu
            v-model="tasks.priority"
            :items="cat.options('taskPriority')"
            label-key="name"
            value-key="id"
            placeholder="Priority"
            size="sm"
            clear
            :search-input="false"
            class="w-36"
            @update:model-value="onFilterChange"
          />
          <div class="ml-auto">
            <TaskFilters />
          </div>
        </template>
      </AppFilterBar>

      <!-- Active advanced-filter chips. Core controls show their own value. -->
      <!-- Not on a phone: the sheet's count carries them there. -->
      <div
        v-if="chips.length && !phone"
        class="flex flex-wrap items-center gap-1.5 border-b border-surface-100 px-4 py-2.5 dark:border-surface-700"
      >
        <span
          v-for="chip in chips"
          :key="chip.key"
          class="inline-flex items-center gap-1 bg-surface-100 py-0.5 pl-2 pr-1 text-2xs font-medium text-surface-600 dark:bg-surface-800 dark:text-surface-300"
        >
          <span v-if="chip.prefix" class="text-surface-400">{{ chip.prefix }}:</span>
          {{ chip.label }}
          <button
            type="button"
            class="flex h-3.5 w-3.5 items-center justify-center text-surface-400 hover:bg-surface-200 hover:text-surface-600 dark:hover:bg-surface-700 dark:hover:text-surface-200"
            :aria-label="`Remove ${chip.label}`"
            @click="chip.remove"
          >
            <UIcon name="i-lucide-x" class="text-[9px]" />
          </button>
        </span>
      </div>

      <div
        v-if="twoPanes"
        data-test="tasks-master-detail"
        class="grid lg:grid-cols-[22rem_minmax(0,1fr)]"
      >
        <div class="border-b border-surface-200 lg:border-b-0 lg:border-r dark:border-surface-700">
          <TaskList
            :items="tasks.items"
            :selected-id="selectedId"
            :grouped="grouped"
            :class="{ 'opacity-60': tasks.loading }"
            @select="pick"
          />
          <div class="px-2 pb-2">
            <AppPaginator
              :rows="tasks.pageSize"
              :total-records="tasks.totalCount"
              :page-number="tasks.pageNumber"
              @page="onPage"
            />
          </div>
        </div>
        <div v-if="!narrow" class="min-w-0">
          <TaskPane
            v-if="selectedId"
            :task-id="selectedId"
            @changed="onChanged"
            @missing="selection.dropMissing"
          />
        </div>
      </div>

      <div v-else-if="tasks.loading" class="flex justify-center py-16">
        <UIcon name="i-lucide-loader-circle" class="animate-spin text-2xl text-surface-400" />
      </div>

      <!-- Checked first: a failed read leaves no rows, and without this the
           empty statement below would claim there are none. -->
      <AppFailedState
        v-else-if="tasks.error"
        compact
        title="Tasks could not be loaded"
        :retrying="tasks.loading"
        @retry="tasks.fetch()"
      />
      <AppEmptyState
        v-else-if="tasks.hasActiveFilters"
        compact
        icon="i-lucide-search"
        title="No tasks match your filters"
        subtitle="Try removing a filter to widen the results"
      >
        <template #action>
          <UButton
            color="neutral"
            variant="outline"
            label="Clear Filters"
            icon="i-lucide-funnel-x"
            @click="tasks.resetFilters()"
          />
        </template>
      </AppEmptyState>
      <AppEmptyState
        v-else
        compact
        icon="i-lucide-square-check"
        title="Nothing open"
        subtitle="No open tasks on this queue. Create one, or widen the status filter."
      />
    </AppCard>

    <USlideover
      v-if="narrow"
      v-model:open="sheetOpen"
      data-test="task-sheet"
      side="bottom"
      :close="false"
      :ui="{ content: 'h-[calc(100dvh-0.75rem)] max-h-none', header: 'min-h-13 px-1.5 py-1 sm:px-1.5', body: 'p-0 sm:p-0' }"
    >
      <template #title>
        <button
          type="button"
          data-test="tasks-back"
          class="flex min-h-11 items-center gap-1.5 px-2.5 text-[15px] font-semibold text-surface-900 dark:text-surface-50"
          @click="detailOpen = false"
        >
          <UIcon name="i-lucide-arrow-left" class="size-4.5" aria-hidden="true" />All tasks
        </button>
      </template>
      <template #description>
        <span v-if="position" data-test="tasks-position" class="ledger-label pr-2.5 text-surface-500 dark:text-surface-400">{{ position }}</span>
      </template>
      <template #body>
        <TaskPane
          v-if="selectedId"
          :task-id="selectedId"
          @changed="onChanged"
          @missing="selection.dropMissing"
        />
      </template>
    </USlideover>
  </section>
</template>
