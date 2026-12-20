<script setup lang="ts">
/**
 * TaskPicker — pick a task to point something at.
 *
 * A twin of `ProjectPicker` / `ProjectCampaignPicker` / `ContactPartnerPicker`:
 * tasks are a paged, searchable resource rather than a catalogue, so this is a
 * UInputMenu backed by SERVER search — the first page when the dropdown opens,
 * then a debounced query as the text changes.
 *
 * NOT `TaskOwnerPicker`, which is a different thing under a confusable name: that
 * one picks the OWNER a new task attaches to. This one picks a task.
 *
 * The fetch is ISOLATED — a direct `useApi()` call, NOT `useTasksListStore` —
 * so picking a task here can never disturb the tasks list page or a panel. That
 * matters more than usual: `useTasksListStore` defaults to `scope: 'mine'`, so
 * borrowing it would silently narrow this control to the caller's own tasks.
 *
 * SCOPE IS DELIBERATELY UNSET. The store's default is the caller's own queue,
 * which is right for that page and wrong here — the reason to filter notes by a
 * task is usually a task someone ELSE is doing.
 *
 * Emits only the selected task's id (or undefined). Free text never becomes an
 * id (the model only ever takes a listed row).
 *
 * PERMISSIONS: this searches `/api/tasks` (`srm:tasks.read`) from inside a
 * surface gated on some other resource — reading notes does not imply reading
 * tasks. Gated on `canRead('tasks')` and disabled with an explanation rather
 * than hidden, plus the `soft` forbidden policy so a stale-grant 403 toasts
 * instead of navigating away and destroying the caller's filter state.
 */
import type { TaskListItem, TaskPage } from '~~/layers/tasks/types/task'
import { TASK_ROUTES } from '~~/layers/tasks/constants/task-routes'
import { statusTone } from '~~/layers/tasks/constants/task-status'
import { useSrmAccess } from '~~/layers/shared/composables/useSrmAccess'

const taskId = defineModel<string | undefined>('taskId')

const props = withDefaults(
  defineProps<{
    /** Seeds the display without a fetch when a value is already held. */
    initial?: { id: string, name: string } | null
    invalid?: boolean
    label?: string
    placeholder?: string
  }>(),
  { initial: null, invalid: false, label: 'Task', placeholder: 'Search tasks…' },
)

const PAGE_SIZE = 20

const { canRead } = useSrmAccess()
const canSearch = computed(() => canRead('tasks'))

// Held under the list rows' own label key, so a seeded value and a picked
// row display the same way.
const selected = ref<{ id: string, title: string } | null>(
  props.initial ? { id: props.initial.id, title: props.initial.name } : null,
)
const suggestions = ref<TaskListItem[]>([])
const totalCount = ref(0)
const loading = ref(false)

const term = ref('')
const open = ref(false)

// `description` is a list-row key of the input menu's own (a second line it
// would render), typed as a string; the rows here render through the #item
// slot, so only the null needs mapping away.
const items = computed(() => suggestions.value.map((t) => ({ ...t, description: t.description ?? undefined })))

async function fetchTasks(term: string) {
  if (!canSearch.value) return
  loading.value = true
  try {
    const api = useApi()
    const page = await api.get<TaskPage>(
      TASK_ROUTES.list,
      {
        ...(term.trim() ? { search: term.trim() } : {}),
        pageNumber: 1,
        pageSize: PAGE_SIZE,
      },
      // Never evict the caller over a task lookup — see the permissions note.
      { forbidden: 'soft' },
    )
    suggestions.value = page.items
    totalCount.value = page.totalCount
  }
  catch {
    // useApi already surfaced the error; leave the suggestions as they were.
  }
  finally {
    loading.value = false
  }
}

// Search when the dropdown opens and whenever the text changes while it is
// open, debounced so typing doesn't fire a request per keystroke. Closing
// resets the text, which must not fetch.
watchDebounced([term, open], ([q, isOpen]) => {
  if (isOpen) fetchTasks(q)
}, { debounce: 300 })

// Emptying the text clears the selection, as it always has: only a listed
// row is ever a value, and no text is none.
function onInput(event: Event) {
  if (!(event.target as HTMLInputElement).value) selected.value = null
}

// The input menu's model is typed as a list row; a seeded value carries only
// the id and label, which is all the display and the id emit read. Empty is
// passed as `null`, never `undefined`: the combobox underneath treats an
// `undefined` model as uncontrolled and would then ignore a clear made here.
const model = computed({
  get: () => selected.value as (typeof items.value)[number] | undefined,
  set: (v) => { selected.value = v ?? null },
})

// The model holds the selected OBJECT; mirror its id outward.
watch(selected, (t) => {
  taskId.value = t?.id ?? undefined
})

</script>

<template>
  <div class="flex flex-col gap-1">
    <label class="text-xs font-semibold text-surface-700 dark:text-surface-300">{{ label }}</label>

    <UInputMenu
      v-model="model"
      v-model:search-term="term"
      v-model:open="open"
      :items="items"
      label-key="title"
      :loading="loading"
      :disabled="!canSearch"
      :placeholder="canSearch ? placeholder : 'Unavailable'"
      ignore-filter
      trailing-icon="i-lucide-chevron-down"
      :color="invalid ? 'error' : undefined"
      :highlight="invalid"
      class="w-full"
      @input="onInput"
    >
      <template #item="{ item }">
        <div class="flex w-full items-center justify-between gap-3 py-0.5">
          <p class="min-w-0 truncate text-[13px] font-medium text-surface-800 dark:text-surface-200">
            {{ item.title }}
          </p>
          <div class="flex shrink-0 items-center gap-1.5">
            <!-- Blocked is a SEPARATE axis with no chip of its own, matching the
                 paused marker `ProjectPicker` shows for the same reason. -->
            <UTooltip v-if="item.isBlocked" text="Blocked" :content="{ side: 'top' }">
              <UIcon
                name="i-lucide-ban"
                class="text-2xs text-rose-500"
                aria-label="Blocked" />
            </UTooltip>
            <AppStatusChip
              v-if="item.status"
              :tone="statusTone(item.status.id)"
              :label="item.status.name"
            />
          </div>
        </div>
      </template>

      <template #content-bottom>
        <p
          v-if="totalCount > suggestions.length"
          class="border-t border-surface-100 px-3 py-2 text-2xs text-surface-400 dark:border-surface-700"
        >
          Showing {{ suggestions.length }} of {{ totalCount }}. Type to narrow.
        </p>
      </template>
    </UInputMenu>

    <!-- Disabled, not hidden. Say why rather than leaving a dead field. -->
    <p v-if="!canSearch" class="flex items-start gap-1.5 text-2xs text-surface-400">
      <UIcon name="i-lucide-lock" class="mt-0.5 text-[10px]" />
      <span>
        You do not have access to view tasks, so this field is unavailable.
        Ask an administrator for task read access to continue.
      </span>
    </p>
  </div>
</template>
