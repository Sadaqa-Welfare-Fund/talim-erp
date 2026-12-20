<script setup lang="ts">
/**
 * TaskPane — the selected task on the right of /tasks. It reads the task by id,
 * so a task linked from off the listed page opens too.
 *
 * Top down: the Blocked or Cancelled banner (never both — a backend invariant,
 * see `TaskDetail`); the title, status, how long it is overdue (live tasks
 * only) or when it was completed, and the tags, with the actions on the right;
 * four facts; the description; then Notes, Documents and Audit trail as folds.
 * The folds start closed — they are there to check, not the reason to open a
 * task — and their panels stay mounted while closed. Each keeps the gate its
 * tab had: notes and documents on their OWN read permission (the fold renders
 * their data), the audit trail on tasks manage. The audit timestamps close the
 * pane as a footer; `createdBy` / `lastModifiedBy` stay off it (raw ids).
 *
 * A missing task (a stale `?task=` link) is told up (`missing`); a failed read
 * offers a retry. A re-read of THIS task — the store adopts every write's
 * response wholesale — is told up (`changed`), so the list and the figures
 * follow. A read of another task starts from null, so it never counts.
 *
 * Edit opens `TaskEditModal` on the task held here. Its save is adopted by the
 * store, so it reaches the page through the same `changed` as every other write.
 */
import AppFailedState from '~~/layers/shared/components/AppFailedState.vue'
import { useSrmAccess } from '~~/layers/shared/composables/useSrmAccess'
import { useTaskStore } from '~~/layers/tasks/stores/useTaskStore'
import { taskOwner } from '~~/layers/tasks/constants/task-owner'
import { statusTone } from '~~/layers/tasks/constants/task-status'

const props = defineProps<{ taskId: string }>()
const emit = defineEmits<{ missing: [], changed: [] }>()

const store = useTaskStore()
const { canRead, canManage } = useSrmAccess()
const { formatDate, formatDateTime } = useAppFormatters()

const load = () => store.fetchOne(props.taskId)
watch(() => props.taskId, () => void load(), { immediate: true })
watch(() => store.notFound, (missing) => { if (missing) emit('missing') })
watch(() => store.current, (next, prev) => {
  if (next && prev && next.id === prev.id) emit('changed')
})

const task = computed(() => (store.current?.id === props.taskId ? store.current : null))

const live = computed(() => ['Pending', 'InProgress'].includes(task.value?.status?.id ?? ''))
const cancelled = computed(() => task.value?.status?.id === 'Cancelled')

/**
 * Calendar days past the due date, in the viewer's calendar: due Friday, read
 * Monday, is 3 days. Raised only while live — the server's `isOverdue` decides
 * whether it is late at all, this only says by how much.
 */
const overdueText = computed(() => {
  const t = task.value
  if (!t?.isOverdue || !live.value) return null
  const due = new Date(t.dueAt)
  const now = new Date()
  const days = Math.round(
    (new Date(now.getFullYear(), now.getMonth(), now.getDate()).getTime()
      - new Date(due.getFullYear(), due.getMonth(), due.getDate()).getTime()) / 86_400_000)
  return days >= 1 ? `Overdue · ${days} ${days === 1 ? 'day' : 'days'}` : 'Overdue'
})

function provenance(who: { name: string } | null, when: string | null): string | null {
  return [who ? `by ${who.name}` : null, when ? formatDate(when) : null].filter(Boolean).join(' · ') || null
}

const owner = computed(() => (task.value ? taskOwner(task.value) : null))

const folds = computed(() => [
  { key: 'notes', label: 'Notes', shown: canRead('notes') },
  { key: 'documents', label: 'Documents', shown: canRead('documents') },
  { key: 'audit', label: 'Audit trail', shown: canManage('tasks') },
].filter((f) => f.shown))

const open = reactive<Record<string, boolean>>({ notes: false, documents: false, audit: false })

const editing = ref(false)

const factCell = 'bg-surface-0 px-3 py-2.5 dark:bg-surface-800'
</script>

<template>
  <div v-if="store.loading && !task" class="flex justify-center py-16">
    <UIcon name="i-lucide-loader-circle" class="animate-spin text-2xl text-surface-400" />
  </div>

  <AppFailedState
    v-else-if="!task && store.error && !store.notFound"
    title="Task could not be loaded"
    subtitle="The request did not complete, so this task is not known to be missing. Try again."
    :retrying="store.loading"
    @retry="load"
  />

  <article v-else-if="task" data-test="task-pane" class="flex flex-col gap-5 p-6 max-md:p-4">
    <div
      v-if="task.isBlocked"
      data-test="task-pane-blocked"
      class="flex flex-wrap items-center gap-x-2 gap-y-0.5 border border-amber-200 bg-amber-50 px-4 py-2.5 text-[13px] font-medium text-amber-700 dark:border-amber-900/50 dark:bg-amber-950/30 dark:text-amber-300"
    >
      <UIcon name="i-lucide-ban" class="text-sm" aria-hidden="true" />
      <span>Blocked{{ task.blockReason ? `: ${task.blockReason}` : '' }}</span>
      <span v-if="provenance(task.blockedBy, task.blockedOnUtc)" class="text-amber-600/80 dark:text-amber-400/70">· {{ provenance(task.blockedBy, task.blockedOnUtc) }}</span>
    </div>
    <div
      v-else-if="cancelled"
      data-test="task-pane-cancelled"
      class="flex flex-wrap items-center gap-x-2 gap-y-0.5 border border-rose-200 bg-rose-50 px-4 py-2.5 text-[13px] font-medium text-rose-700 dark:border-rose-900/50 dark:bg-rose-950/30 dark:text-rose-300"
    >
      <UIcon name="i-lucide-circle-x" class="text-sm" aria-hidden="true" />
      <span>Cancelled{{ task.cancellationReason ? `: ${task.cancellationReason}` : '' }}</span>
      <span v-if="provenance(task.cancelledBy, task.cancelledOnUtc)" class="text-rose-600/80 dark:text-rose-400/70">· {{ provenance(task.cancelledBy, task.cancelledOnUtc) }}</span>
    </div>

    <header class="flex flex-wrap items-start justify-between gap-4">
      <div class="min-w-0 flex-1">
        <div class="flex flex-wrap items-center gap-2.5">
          <h2 class="text-xl font-semibold text-surface-900 dark:text-surface-50">{{ task.title }}</h2>
          <AppStatusChip v-if="task.status" :tone="statusTone(task.status.id)" :label="task.status.name" />
          <span v-if="overdueText" data-test="task-pane-overdue"><AppStatusChip tone="danger" :label="overdueText" /></span>
          <span
            v-if="task.status?.id === 'Completed' && task.completedOnUtc"
            data-test="task-pane-completed"
            class="text-xs text-surface-500 dark:text-surface-400"
          >Completed {{ formatDate(task.completedOnUtc) }}</span>
        </div>
        <p v-if="task.tags.length" class="mt-2 flex items-center gap-1 text-2xs text-surface-400">
          <UIcon name="i-lucide-tag" class="shrink-0 text-[9px]" aria-hidden="true" />
          <span>{{ task.tags.map((t) => t.name).join(', ') }}</span>
        </p>
      </div>
      <div v-if="canManage('tasks')" data-test="task-pane-actions" class="flex flex-wrap justify-end gap-2">
        <UButton
          data-test="task-pane-edit"
          label="Edit"
          icon="i-lucide-pencil"
          color="neutral"
          variant="outline"
          @click="editing = true"
        />
        <TaskStatusActions :task="task" />
        <TaskBlockActions :task="task" />
      </div>
    </header>

    <dl
      data-test="task-pane-facts"
      class="grid grid-cols-2 gap-px border border-surface-200 bg-surface-200 xl:grid-cols-4 dark:border-surface-700 dark:bg-surface-700"
    >
      <div :class="factCell">
        <dt class="ledger-label text-surface-500 dark:text-surface-400">Due</dt>
        <!-- formatDateTime: dueAt is the one field here carrying a time of day. -->
        <dd class="mt-1 text-[13px] tabular-nums" :class="task.isOverdue && live ? 'ledger-ink-alert font-semibold' : 'text-surface-900 dark:text-surface-50'">{{ formatDateTime(task.dueAt) }}</dd>
      </div>
      <div :class="factCell">
        <dt class="ledger-label text-surface-500 dark:text-surface-400">Assignee</dt>
        <dd class="mt-1 text-[13px] text-surface-900 dark:text-surface-50">{{ task.assignee?.name ?? '—' }}</dd>
      </div>
      <div :class="factCell">
        <dt class="ledger-label text-surface-500 dark:text-surface-400">Priority · Type</dt>
        <dd class="mt-1 text-[13px] text-surface-900 dark:text-surface-50">{{ [task.priority?.name, task.taskType?.name].filter(Boolean).join(' · ') || '—' }}</dd>
      </div>
      <div data-test="task-pane-related" :class="factCell">
        <dt class="ledger-label text-surface-500 dark:text-surface-400">Related to</dt>
        <dd class="mt-1 flex min-w-0 items-center gap-1.5 text-[13px]">
          <template v-if="owner">
            <UIcon :name="owner.icon" class="shrink-0 text-surface-500" aria-hidden="true" />
            <NuxtLink :to="owner.to" class="truncate text-primary-700 hover:underline dark:text-primary-300">{{ owner.name }}</NuxtLink>
          </template>
          <span v-else class="text-surface-400">—</span>
        </dd>
      </div>
    </dl>

    <section v-if="task.description" data-test="task-pane-description" class="flex flex-col gap-2">
      <h3 class="ledger-label border-b border-surface-200 pb-1.5 text-surface-500 dark:border-surface-700 dark:text-surface-400">Description</h3>
      <p class="whitespace-pre-line text-sm leading-relaxed text-surface-800 dark:text-surface-100">{{ task.description }}</p>
    </section>

    <div>
      <section
        v-for="f in folds"
        :key="f.key"
        data-test="task-fold"
        :data-key="f.key"
        class="border-t border-surface-200 py-1.5 dark:border-surface-700"
      >
        <button
          type="button"
          data-test="task-fold-toggle"
          :aria-expanded="open[f.key] ? 'true' : 'false'"
          :aria-controls="`task-fold-${f.key}-body`"
          class="flex w-full items-center gap-2 py-1.5 text-left"
          @click="open[f.key] = !open[f.key]"
        >
          <UIcon
            name="i-lucide-chevron-right"
            class="shrink-0 text-surface-500 transition-transform duration-150 motion-reduce:transition-none dark:text-surface-400"
            :class="{ 'rotate-90': open[f.key] }"
            aria-hidden="true"
          />
          <h3 class="text-2xs font-semibold uppercase tracking-wider text-surface-400">{{ f.label }}</h3>
        </button>
        <UCollapsible :open="open[f.key]" :unmount-on-hide="false" @update:open="(v: boolean) => (open[f.key] = v)">
          <template #content>
            <div :id="`task-fold-${f.key}-body`" class="pb-1 pt-2">
              <NotesPanel v-if="f.key === 'notes'" owner-kind="task" :owner-id="task.id" :owner-name="task.title" />
              <DocumentsPanel v-else-if="f.key === 'documents'" owner-kind="task" :owner-id="task.id" :owner-name="task.title" />
              <TaskAuditTrailPanel v-else :task-id="task.id" />
            </div>
          </template>
        </UCollapsible>
      </section>
    </div>

    <TaskEditModal v-if="canManage('tasks')" v-model:visible="editing" :task="task" />

    <footer class="flex flex-wrap gap-x-6 gap-y-1 border-t border-surface-200 pt-3 text-2xs text-surface-400 dark:border-surface-700">
      <span>Created: {{ formatDateTime(task.createdOnUtc) }}</span>
      <span>Last modified: {{ formatDateTime(task.lastModifiedOnUtc) }}</span>
    </footer>
  </article>
</template>
