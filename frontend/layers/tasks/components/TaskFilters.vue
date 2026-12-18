<script setup lang="ts">
/**
 * TaskFilters — the advanced-filter popover for the tasks list.
 *
 * Holds the filters that don't earn a spot in the always-visible core row: task
 * type, tags, the blocked tri-state, overdue-only, and the due-date window. Binds
 * straight to the list store's filter refs and live-applies on every change — the
 * active-chip row on the page is the source of truth, so there is no explicit
 * Apply button.
 *
 * Task type sits here rather than inline because it is a reference-data facet
 * reached for occasionally; status and priority are the axes the list is read
 * along every visit, so they stay in the core row.
 *
 * The fields themselves are `TaskFilterFields`, shared with the phone sheet.
 */
import { useTasksListStore } from '../stores/useTasksListStore'

const store = useTasksListStore()
const cat = useCataloguesStore()

// Catalogues THIS component's controls bind. The page loads status/priority for
// its own. (No load is deferred by living here: the trigger button means this
// component is always mounted, so `onMounted` fires with the page either way —
// the same as `ProjectFilters` and `country`.)
onMounted(() => cat.ensureLoaded(['taskType', 'tag']))

// Count of advanced groups with a value — drives the trigger's badge.
const activeCount = computed(() => {
  let n = 0
  if (store.taskTypeIds.length) n++
  if (store.tagIds.length) n++
  if (store.blocked !== undefined) n++
  if (store.overdueOnly) n++
  if (store.dueFrom) n++
  if (store.dueTo) n++
  return n
})

function clearAdvanced() {
  store.taskTypeIds = []
  store.tagIds = []
  store.blocked = undefined
  store.overdueOnly = false
  store.dueFrom = null
  store.dueTo = null
  store.applyFilters()
}
</script>

<template>
  <UPopover>
    <UButton
      color="neutral"
      variant="outline"
      icon="i-lucide-sliders-horizontal"
    >
      Filters
      <UBadge v-if="activeCount" :label="String(activeCount)" size="sm" color="error" class="size-4 min-w-0 justify-center p-0" />
    </UButton>

    <template #content>
      <div class="flex w-80 flex-col gap-4">
        <TaskFilterFields />

        <div class="flex justify-end">
          <UButton
            color="neutral"
            variant="ghost"
            label="Clear"
            icon="i-lucide-funnel-x"
            :disabled="!activeCount"
            @click="clearAdvanced"
          />
        </div>
      </div>
    </template>
  </UPopover>
</template>
