<script setup lang="ts">
/**
 * TaskFiltersSheet — the tasks list's filters on a phone. A square button
 * beside the search, labelled with how many are set, opens a bottom sheet
 * holding every filter: the desktop's scope tabs, status and priority, then the
 * popover's fields (`TaskFilterFields`).
 *
 * SCOPE COUNTS ONLY WHEN IT LEAVES THE CALLER'S QUEUE. `'mine'` is the default
 * and resting there is not a filter anyone set; `'all'` is a widening, so it
 * counts. A caller with no local user id is forced onto `'all'` by the page and
 * never sees the control, so for them it is not counted and Clear all leaves it
 * alone: there is no `'mine'` to go back to.
 *
 * The count leaves out the search: it sits beside the button, in plain sight.
 *
 * Each pick live-applies, as on a desktop. Clear all resets every filter in the
 * sheet in one read and keeps the search; Show tasks closes the sheet.
 */
import { OPEN_STATUS, useTasksListStore } from '~~/layers/tasks/stores/useTasksListStore'

const store = useTasksListStore()
const cat = useCataloguesStore()

const { id: myUserId } = useMyAccess()
const canScope = computed(() => myUserId.value != null)

const scopeOptions = [
  { name: 'Assigned to me', value: 'mine' },
  { name: 'All tasks', value: 'all' },
]

// Same list as the desktop select: "Open" ahead of the catalogue statuses.
const statusOptions = computed(() => [{ id: OPEN_STATUS, name: 'Open' }, ...cat.options('taskStatus')])

// The fields' catalogues, loaded by the trigger: the fields mount only once the
// sheet opens, and the count must not wait on them.
onMounted(() => cat.ensureLoaded(['taskStatus', 'taskPriority', 'taskType', 'tag']))

const open = ref(false)

const activeCount = computed(() =>
  (canScope.value && store.scope !== 'mine' ? 1 : 0)
  + (store.status !== OPEN_STATUS ? 1 : 0)
  + (store.priority != null ? 1 : 0)
  + (store.taskTypeIds.length ? 1 : 0)
  + (store.tagIds.length ? 1 : 0)
  + (store.blocked !== undefined ? 1 : 0)
  + (store.overdueOnly ? 1 : 0)
  + (store.dueFrom ? 1 : 0)
  + (store.dueTo ? 1 : 0))

function apply() {
  store.applyFilters()
}

function clearAll() {
  if (canScope.value) store.scope = 'mine'
  store.status = OPEN_STATUS
  store.priority = null
  store.taskTypeIds = []
  store.tagIds = []
  store.blocked = undefined
  store.overdueOnly = false
  store.dueFrom = null
  store.dueTo = null
  apply()
}
</script>

<template>
  <USlideover v-model:open="open" side="bottom" title="Filters">
    <button
      type="button"
      data-test="task-filters-phone-trigger"
      :aria-label="activeCount ? `Filters, ${activeCount} active` : 'Filters'"
      class="relative flex size-10 shrink-0 items-center justify-center border"
      :class="activeCount
        ? 'border-surface-900 bg-surface-900 text-surface-0 dark:border-surface-0 dark:bg-surface-0 dark:text-surface-900'
        : 'border-surface-300 bg-surface-0 text-surface-900 dark:border-surface-600 dark:bg-surface-800 dark:text-surface-50'"
      @click="open = true"
    >
      <UIcon name="i-lucide-sliders-horizontal" class="size-4.5" aria-hidden="true" />
      <span
        v-if="activeCount"
        data-test="task-filters-phone-count"
        class="absolute right-1 top-0.5 text-2xs font-semibold tabular-nums"
        aria-hidden="true"
      >{{ activeCount }}</span>
    </button>

    <template #body>
      <div class="flex flex-col gap-4">
        <div v-if="canScope" data-test="task-filters-scope" class="flex flex-col gap-1">
          <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">Show</span>
          <USelect
            v-model="store.scope"
            :items="scopeOptions"
            label-key="name"
            value-key="value"
            class="w-full"
            aria-label="Whose tasks"
            @update:model-value="apply"
          />
        </div>

        <div data-test="task-filters-status" class="flex flex-col gap-1">
          <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">Status</span>
          <USelectMenu
            v-model="store.status"
            :items="statusOptions"
            label-key="name"
            value-key="id"
            placeholder="All statuses"
            clear
            :search-input="false"
            class="w-full"
            aria-label="Status"
            @update:model-value="apply"
          />
        </div>

        <div data-test="task-filters-priority" class="flex flex-col gap-1">
          <span class="text-xs font-semibold text-surface-700 dark:text-surface-300">Priority</span>
          <USelectMenu
            v-model="store.priority"
            :items="cat.options('taskPriority')"
            label-key="name"
            value-key="id"
            placeholder="Any priority"
            clear
            :search-input="false"
            class="w-full"
            aria-label="Priority"
            @update:model-value="apply"
          />
        </div>

        <TaskFilterFields />
      </div>
    </template>

    <!-- Clear all over the main action, outlined so Show tasks stays the one to reach for. -->
    <template #footer>
      <div class="flex w-full flex-col gap-2">
        <UButton
          data-test="task-filters-clear-all"
          color="neutral"
          variant="outline"
          block
          size="lg"
          label="Clear all"
          :disabled="!activeCount"
          @click="clearAll"
        />
        <UButton data-test="task-filters-done" block size="lg" label="Show tasks" @click="open = false" />
      </div>
    </template>
  </USlideover>
</template>
