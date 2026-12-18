// @vitest-environment nuxt
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'

// See UserMenu.test.ts: unmocked, the global auth middleware never settles here.
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

import TaskList from '~~/layers/tasks/components/TaskList.vue'
import type { TaskListItem } from '~~/layers/tasks/types/task'

// Monday 23 Nov 2026, 10:00 local.
const at = (day: number, hour = 12) => new Date(2026, 10, day, hour, 0).toISOString()

function row(id: string, over: Partial<TaskListItem> = {}): TaskListItem {
  return {
    id,
    title: `Task ${id}`,
    description: null,
    dueAt: at(30),
    taskType: null,
    priority: { id: 'Medium', name: 'Medium', code: null },
    status: { id: 'Pending', name: 'Pending', code: null },
    assignee: null,
    isOverdue: false,
    isBlocked: false,
    partner: null,
    campaign: null,
    project: null,
    contact: null,
    tags: [],
    createdOnUtc: at(1),
    ...over,
  } as TaskListItem
}

const items = [
  row('late', { dueAt: at(20), isOverdue: true }),
  row('today', { dueAt: at(23, 17) }),
  row('later', { dueAt: at(30) }),
]

function mount(props: { items: TaskListItem[], selectedId: string | null, grouped: boolean }) {
  return mountSuspended(TaskList, { props })
}

beforeEach(() => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 10, 23, 10, 0))
})
afterEach(() => vi.useRealTimers())

describe('TaskList', () => {
  it('groups rows under due-date headers when grouped', async () => {
    const w = await mount({ items, selectedId: null, grouped: true })

    expect(w.findAll('[data-test="task-group-label"]').map((h) => h.text())).toEqual(['Overdue', 'Today', 'Later'])
    expect(w.findAll('[data-test="task-row-due"]').map((d) => d.text())).toEqual(['20 Nov', '17:00', '30 Nov'])
  })

  it('lists flat, with no headers, when not grouped', async () => {
    const w = await mount({ items, selectedId: null, grouped: false })

    expect(w.findAll('[data-test="task-group-label"]')).toHaveLength(0)
    expect(w.findAll('[data-test="task-row"]')).toHaveLength(3)
  })

  it('selects a row on click and marks the selected one', async () => {
    const w = await mount({ items, selectedId: 'today', grouped: true })

    await w.findAll('[data-test="task-row"]')[2]!.trigger('click')

    expect(w.emitted('select')).toEqual([['later']])
    expect(w.findAll('[data-test="task-row"]').map((r) => r.attributes('aria-current'))).toEqual([undefined, 'true', undefined])
  })

  it('moves the selection with the arrow keys, across groups', async () => {
    const w = await mount({ items, selectedId: 'late', grouped: true })

    await w.find('[data-test="task-list"]').trigger('keydown', { key: 'ArrowDown' })
    await w.find('[data-test="task-list"]').trigger('keydown', { key: 'ArrowUp' })

    expect(w.emitted('select')).toEqual([['today']])
  })

  it('rings a blocked task as blocked whatever its status, and marks Blocked over Urgent over High', async () => {
    const w = await mount({
      items: [
        row('a', { isBlocked: true, status: { id: 'InProgress', name: 'In Progress', code: null }, priority: { id: 'Urgent', name: 'Urgent', code: null } }),
        row('b', { priority: { id: 'Urgent', name: 'Urgent', code: null } }),
        row('c', { priority: { id: 'High', name: 'High', code: null } }),
        row('d', { status: { id: 'InProgress', name: 'In Progress', code: null } }),
      ] as TaskListItem[],
      selectedId: null,
      grouped: false,
    })

    expect(w.findAll('[data-test="task-row-ring"]').map((r) => r.attributes('data-state'))).toEqual(['Blocked', 'Pending', 'Pending', 'InProgress'])
    expect(w.findAll('[data-test="task-row-mark"]').map((m) => m.text())).toEqual(['Blocked', 'Urgent', 'High', ''])
  })

  it('names the owner and the assignee on the second line', async () => {
    const w = await mount({
      items: [row('a', { partner: { id: 'p1', name: 'Acme' }, assignee: { id: 'u1', name: 'Ayşe' } })] as TaskListItem[],
      selectedId: null,
      grouped: false,
    })

    expect(w.find('[data-test="task-row-who"]').text()).toBe('Acme · Ayşe')
  })
})
