<script setup lang="ts">
/**
 * TaskList — the tasks down the left of /tasks. Rows are buttons, the selected
 * one marked by its background alone, and up/down move the selection.
 *
 * Grouped by due date (Overdue / Today / This week / Later,
 * `task-due-groups.ts`) while the list shows live tasks; the page passes
 * `grouped: false` for any other status, where a due-date bucket says nothing.
 * Groups are of the page on screen and carry no count.
 *
 * A row: a ring for the status (blocked wins), the title, the due in its
 * group's form (red when overdue); then the owner and the assignee, and
 * Blocked / Urgent / High at the right. The status is said in words to a
 * screen reader, since the ring is decoration.
 */
import type { TaskListItem } from '~~/layers/tasks/types/task'
import { taskOwner } from '~~/layers/tasks/constants/task-owner'
import { dueLabel, groupByDue, type DueGroup, type DueGroupKey } from '~~/layers/tasks/constants/task-due-groups'

const props = defineProps<{ items: TaskListItem[], selectedId: string | null, grouped: boolean }>()
const emit = defineEmits<{ select: [id: string] }>()

const groups = computed<DueGroup<TaskListItem>[]>(() =>
  props.grouped
    ? groupByDue(props.items, new Date())
    : [{ key: 'later', label: '', items: props.items }])

// Arrow keys walk the rows in the order they are drawn, across group headers.
const ordered = computed(() => groups.value.flatMap((g) => g.items))

function move(step: number) {
  const index = ordered.value.findIndex((i) => i.id === props.selectedId)
  const next = ordered.value[index + step]
  if (next) emit('select', next.id)
}

function due(t: TaskListItem, group: DueGroupKey): string {
  return dueLabel(t.dueAt, props.grouped ? group : 'later')
}

function ringState(t: TaskListItem): string {
  return t.isBlocked ? 'Blocked' : (t.status?.id ?? 'Pending')
}

const RING: Record<string, string> = {
  Blocked: 'border-current ledger-ink-alert',
  Pending: 'border-surface-400 dark:border-surface-500',
  InProgress: 'border-current ledger-ink-flash bg-[linear-gradient(90deg,currentColor_50%,transparent_50%)]',
  Completed: 'border-surface-400 bg-surface-400 dark:border-surface-500 dark:bg-surface-500',
  Cancelled: 'border-dashed border-surface-400 dark:border-surface-500',
}

function mark(t: TaskListItem): { text: string, class: string } {
  if (t.isBlocked) return { text: 'Blocked', class: 'ledger-ink-alert' }
  if (t.priority?.id === 'Urgent') return { text: 'Urgent', class: 'ledger-ink-alert' }
  if (t.priority?.id === 'High') return { text: 'High', class: 'ledger-ink-flash' }
  return { text: '', class: '' }
}

function who(t: TaskListItem): string {
  return [taskOwner(t)?.name, t.assignee?.name].filter(Boolean).join(' · ')
}
</script>

<template>
  <div
    data-test="task-list"
    @keydown.down.prevent="move(1)"
    @keydown.up.prevent="move(-1)"
  >
    <section v-for="g in groups" :key="g.key" data-test="task-group">
      <h3
        v-if="grouped"
        data-test="task-group-label"
        class="ledger-label border-b border-surface-200 bg-surface-50 px-4 pt-2 pb-1.5 dark:border-surface-700 dark:bg-surface-900/40"
        :class="g.key === 'overdue' ? 'ledger-ink-alert' : g.key === 'today' ? 'text-surface-900 dark:text-surface-50' : 'text-surface-500 dark:text-surface-400'"
      >
        {{ g.label }}
      </h3>
      <ul class="divide-y divide-surface-200 dark:divide-surface-700">
        <li v-for="t in g.items" :key="t.id">
          <button
            type="button"
            data-test="task-row"
            class="grid w-full grid-cols-[18px_minmax(0,1fr)_auto] items-center gap-x-2.5 gap-y-0.5 px-4 py-2.5 text-left"
            :class="t.id === selectedId
              ? 'bg-surface-100 dark:bg-surface-900/50'
              : 'hover:bg-surface-50 dark:hover:bg-surface-900/25'"
            :aria-current="t.id === selectedId ? 'true' : undefined"
            @click="emit('select', t.id)"
          >
            <span
              data-test="task-row-ring"
              :data-state="ringState(t)"
              class="ledger-round size-3 border-[1.5px]"
              :class="RING[ringState(t)]"
              aria-hidden="true"
            />
            <span class="truncate text-[13px] font-semibold text-surface-800 dark:text-surface-100">{{ t.title }}</span>
            <span
              data-test="task-row-due"
              class="whitespace-nowrap text-right text-xs tabular-nums"
              :class="t.isOverdue ? 'ledger-ink-alert font-semibold' : 'text-surface-500 dark:text-surface-400'"
            >{{ due(t, g.key) }}</span>
            <span class="sr-only">{{ t.status?.name }}{{ t.isBlocked ? ', blocked' : '' }}</span>
            <span aria-hidden="true" />
            <span data-test="task-row-who" class="truncate text-xs text-surface-500 dark:text-surface-400">{{ who(t) }}</span>
            <span data-test="task-row-mark" class="whitespace-nowrap text-right text-2xs font-semibold" :class="mark(t).class">{{ mark(t).text }}</span>
          </button>
        </li>
      </ul>
    </section>
  </div>
</template>
