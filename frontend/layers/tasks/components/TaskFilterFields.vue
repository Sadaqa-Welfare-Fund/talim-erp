<script setup lang="ts">
/**
 * TaskFilterFields — the advanced filters of the tasks list: task type, tags,
 * the blocked tri-state, overdue-only and the due window. Shared by the desktop
 * popover (`TaskFilters`) and the phone sheet (`TaskFiltersSheet`), so the two
 * never drift. Binds straight to the list store and live-applies every change.
 *
 * The two booleans get DIFFERENT controls on purpose. `blocked` is tri-state
 * because `false` is a real query ("only unblocked"), so it needs a third choice
 * to mean "either" — the same shape `PartnerFilters` gives MoU. `overdueOnly`
 * narrows only when true, so a switch is honest: off IS the absence of a filter.
 *
 * The catalogues these controls bind are loaded by the trigger that mounts this
 * (the popover and the sheet), so the trigger's count never waits on them.
 */
import { useTasksListStore } from '../stores/useTasksListStore'

const store = useTasksListStore()
const cat = useCataloguesStore()
const { toIsoDate } = useAppFormatters()

// Blocked tri-state. The segmented control can't hold `undefined`, so proxy through a code.
type BlockedChoice = 'all' | 'yes' | 'no'
const blockedOptions: { label: string, value: BlockedChoice }[] = [
  { label: 'All', value: 'all' },
  { label: 'Blocked', value: 'yes' },
  { label: 'Not blocked', value: 'no' },
]
const blockedChoice = computed<BlockedChoice>({
  get: () => (store.blocked === undefined ? 'all' : store.blocked ? 'yes' : 'no'),
  set: (choice) => {
    store.blocked = choice === 'all' ? undefined : choice === 'yes'
    apply()
  },
})

// Date-window bridge: AppDatePicker holds a Date, the store holds date strings.
// `toIsoDate`, NOT `toISOString()`. The endpoint takes a DATE and rejects a
// timestamp with a 400 — but the trap is the naive fix, not the old code:
// `toISOString()` reports the UTC day, and for a caller east of UTC local
// midnight falls on the day BEFORE. This app formats en-AU and its callers sit
// at UTC+3, so that conversion would shift every filter back a day, return 200,
// and show the wrong rows. `toIsoDate` reads the local parts and never converts.
const dueFromDate = computed<Date | null>({
  get: () => (store.dueFrom ? new Date(store.dueFrom) : null),
  set: (d) => { store.dueFrom = d ? toIsoDate(d) : null },
})
const dueToDate = computed<Date | null>({
  get: () => (store.dueTo ? new Date(store.dueTo) : null),
  set: (d) => { store.dueTo = d ? toIsoDate(d) : null },
})

// Every control applies on change; two-way binding keeps the store authoritative
// so the page's chip row and these fields never drift.
function apply() {
  store.applyFilters()
}
</script>

<template>
  <div class="flex flex-col gap-4">
    <!-- Task type — OR on the backend: a task matching ANY selected type is
         returned. The opposite of the tags below, which is why that one says
         so out loud and this one has nothing to warn about. -->
    <div class="flex flex-col gap-1">
      <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Task type</label>
      <USelectMenu
        v-model="store.taskTypeIds"
        :items="cat.options('taskType')"
        label-key="name"
        value-key="id"
        multiple
        placeholder="Any type"
        size="sm"
        @update:model-value="apply"
      >
        <template #default="{ modelValue, ui }">
          <AppMultiSelectValue :model-value="modelValue" :items="cat.options('taskType')" :max-labels="2" placeholder="Any type" :ui="ui" />
        </template>
      </USelectMenu>
    </div>

    <!-- Tags — AND on the backend, the lone array filter that intersects
         rather than unions. Said out loud, or a second tag reads as widening
         and the shrinking result set looks broken. The chip row on the page
         cannot carry this distinction (type chips and tag chips look alike),
         so this caption is the only place it is stated. -->
    <div class="flex flex-col gap-1">
      <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Tags</label>
      <USelectMenu
        v-model="store.tagIds"
        :items="cat.options('tag')"
        label-key="name"
        value-key="id"
        multiple
        placeholder="Any tag"
        size="sm"
        @update:model-value="apply"
      >
        <template #default="{ modelValue, ui }">
          <AppMultiSelectValue :model-value="modelValue" :items="cat.options('tag')" :max-labels="2" placeholder="Any tag" :ui="ui" />
        </template>
      </USelectMenu>
      <p class="text-2xs text-surface-400">
        Matches tasks carrying <span class="font-semibold">all</span> selected tags.
      </p>
    </div>

    <!-- Blocked: tri-state so "All" can mean send-nothing. -->
    <div class="flex flex-col gap-1.5">
      <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">Blocked</label>
      <AppSelectButton
        v-model="blockedChoice"
        :options="blockedOptions"
        option-label="label"
        option-value="value"
        :allow-empty="false"
      />
    </div>

    <!-- Overdue: a switch, not a tri-state. `overdueOnly=false` is not a
         filter for on-time tasks — it is no filter at all. -->
    <div class="flex items-center gap-2">
      <USwitch
        id="tasks-overdue-only"
        v-model="store.overdueOnly"
        @update:model-value="apply"
      />
      <label
        for="tasks-overdue-only"
        class="text-xs font-semibold text-surface-700 dark:text-surface-300"
      >
        Overdue only
      </label>
    </div>

    <!-- Due window: from / to, each independently optional. -->
    <div class="flex flex-col gap-3 border border-surface-200 p-3 dark:border-surface-700">
      <p class="flex items-center gap-1.5 text-2xs font-semibold uppercase tracking-widest text-surface-400">
        <UIcon name="i-lucide-calendar" class="text-[10px]" />
        Due window
      </p>

      <div class="flex flex-col gap-1">
        <label class="text-xs font-medium text-surface-600 dark:text-surface-400">From</label>
        <AppDatePicker
          v-model="dueFromDate"
          placeholder="Any date"
          size="sm"
          show-button-bar
          @update:model-value="apply"
        />
      </div>

      <div class="flex flex-col gap-1">
        <label class="text-xs font-medium text-surface-600 dark:text-surface-400">To</label>
        <AppDatePicker
          v-model="dueToDate"
          placeholder="Any date"
          size="sm"
          show-button-bar
          @update:model-value="apply"
        />
      </div>
    </div>

  </div>
</template>
