// @vitest-environment nuxt
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

// See UserMenu.test.ts: unmocked, the global auth middleware never settles here.
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, post: vi.fn(), put: vi.fn() }))
const perms = vi.hoisted(() => ({ value: new Set<string>() }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: (p: string) => perms.value.has(p) }))

import TaskPane from '~~/layers/tasks/components/TaskPane.vue'
import { useTaskStore } from '~~/layers/tasks/stores/useTaskStore'
import type { TaskDetail } from '~~/layers/tasks/types/task'

const at = (day: number, hour = 12) => new Date(2026, 10, day, hour, 0).toISOString()

function detail(over: Partial<TaskDetail> = {}): TaskDetail {
  return {
    id: 't1',
    title: 'Call the partner',
    description: 'Ask about the second instalment.',
    dueAt: at(20),
    taskType: { id: 'tt', name: 'Call', code: null },
    priority: { id: 'High', name: 'High', code: null },
    status: { id: 'InProgress', name: 'In Progress', code: null },
    assignee: { id: 'u1', name: 'Ayşe' },
    isOverdue: false,
    isBlocked: false,
    partner: { id: 'p1', name: 'Acme' },
    campaign: null,
    project: null,
    contact: null,
    tags: [],
    createdOnUtc: at(1),
    blockReason: null,
    blockedBy: null,
    blockedOnUtc: null,
    completedOnUtc: null,
    cancellationReason: null,
    cancelledBy: null,
    cancelledOnUtc: null,
    createdBy: null,
    lastModifiedOnUtc: at(2),
    lastModifiedBy: null,
    ...over,
  } as TaskDetail
}

const stubs = {
  NotesPanel: true,
  DocumentsPanel: true,
  TaskAuditTrailPanel: true,
  TaskStatusActions: true,
  TaskBlockActions: true,
  TaskEditModal: { name: 'TaskEditModal', props: ['visible', 'task'], template: '<div data-test="edit-modal-stub" />' },
}

async function mount(task: TaskDetail | Error = detail()) {
  if (task instanceof Error) getMock.mockRejectedValue(task)
  else getMock.mockResolvedValue(task)
  const pinia = createPinia()
  setActivePinia(pinia)
  const w = await mountSuspended(TaskPane, { props: { taskId: 't1' }, global: { plugins: [pinia], stubs } })
  await flushPromises()
  return w
}

const foldKeys = (w: Awaited<ReturnType<typeof mount>>) =>
  w.findAll('[data-test="task-fold"]').map((f) => f.attributes('data-key'))

beforeEach(() => {
  getMock.mockReset()
  perms.value = new Set(['srm:tasks.read', 'srm:notes.read', 'srm:documents.read'])
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 10, 23, 10, 0))
})
afterEach(() => vi.useRealTimers())

describe('TaskPane', () => {
  it('reads the task by id and shows its title, facts and description', async () => {
    const w = await mount()

    expect(getMock).toHaveBeenCalledWith('/api/tasks/t1')
    expect(w.find('h2').text()).toBe('Call the partner')
    expect(w.find('[data-test="task-pane-facts"]').text()).toContain('Ayşe')
    expect(w.find('[data-test="task-pane-facts"]').text()).toContain('High · Call')
    expect(w.find('[data-test="task-pane-related"]').text()).toContain('Acme')
    expect(w.find('[data-test="task-pane-description"]').text()).toContain('second instalment')
  })

  it('says how many calendar days a live task is overdue', async () => {
    const w = await mount(detail({ isOverdue: true, dueAt: at(20, 18) }))

    expect(w.find('[data-test="task-pane-overdue"]').text()).toBe('Overdue · 3 days')
  })

  it('raises no overdue chip once the task is finished', async () => {
    const w = await mount(detail({ isOverdue: true, status: { id: 'Completed', name: 'Completed', code: null }, completedOnUtc: at(22) }))

    expect(w.find('[data-test="task-pane-overdue"]').exists()).toBe(false)
    expect(w.find('[data-test="task-pane-completed"]').exists()).toBe(true)
  })

  it('shows the blocked banner with its reason', async () => {
    const w = await mount(detail({ isBlocked: true, blockReason: 'Waiting for bank' }))

    expect(w.find('[data-test="task-pane-blocked"]').text()).toContain('Blocked: Waiting for bank')
    expect(w.find('[data-test="task-pane-cancelled"]').exists()).toBe(false)
  })

  it('shows the cancelled banner with its reason', async () => {
    const w = await mount(detail({ status: { id: 'Cancelled', name: 'Cancelled', code: null }, cancellationReason: 'Duplicate' }))

    expect(w.find('[data-test="task-pane-cancelled"]').text()).toContain('Cancelled: Duplicate')
  })

  it('opens notes and documents folds closed, and keeps the audit trail to managers', async () => {
    const reader = await mount()
    expect(foldKeys(reader)).toEqual(['notes', 'documents'])
    expect(reader.findAll('[data-test="task-fold-toggle"]').map((b) => b.attributes('aria-expanded'))).toEqual(['false', 'false'])

    perms.value.add('srm:tasks.manage')
    const manager = await mount()
    expect(foldKeys(manager)).toEqual(['notes', 'documents', 'audit'])
  })

  it('hides the notes fold from a caller who cannot read notes', async () => {
    perms.value.delete('srm:notes.read')
    const w = await mount()

    expect(foldKeys(w)).toEqual(['documents'])
  })

  it('opens a fold on its toggle', async () => {
    const w = await mount()

    await w.findAll('[data-test="task-fold-toggle"]')[0]!.trigger('click')

    expect(w.findAll('[data-test="task-fold-toggle"]')[0]!.attributes('aria-expanded')).toBe('true')
  })

  it('offers the status and block actions only to a manager', async () => {
    const reader = await mount()
    expect(reader.find('[data-test="task-pane-actions"]').exists()).toBe(false)

    perms.value.add('srm:tasks.manage')
    const manager = await mount()
    expect(manager.find('[data-test="task-pane-actions"]').exists()).toBe(true)
  })

  it('offers Edit only to a manager, opening the modal on the selected task', async () => {
    const reader = await mount()
    expect(reader.find('[data-test="task-pane-edit"]').exists()).toBe(false)

    perms.value.add('srm:tasks.manage')
    const manager = await mount()
    const modal = () => manager.findComponent({ name: 'TaskEditModal' })
    expect(modal().props('visible')).toBe(false)

    await manager.find('[data-test="task-pane-edit"]').trigger('click')

    expect(modal().props('visible')).toBe(true)
    expect(modal().props('task')).toMatchObject({ id: 't1', title: 'Call the partner' })
  })

  it('tells the page when the task is missing', async () => {
    const w = await mount(Object.assign(new Error('Not found'), { statusCode: 404 }))

    expect(w.emitted('missing')).toHaveLength(1)
  })

  it('offers a retry when the read failed', async () => {
    const w = await mount(Object.assign(new Error('Boom'), { statusCode: 500 }))

    expect(w.emitted('missing')).toBeUndefined()
    expect(w.text()).toContain('Task could not be loaded')
  })

  it('closes with the audit timestamps and never prints the raw audit ids', async () => {
    const auditId = 'c0f82899-2915-4877-b2fa-4fa41f8162e8'
    const w = await mount(detail({ createdOnUtc: '2026-07-29T09:00:00Z', createdBy: auditId, lastModifiedBy: auditId }))

    expect(w.text()).toContain('Created: 29/07/2026')
    expect(w.text()).not.toContain(auditId)
  })

  it('renders the missing-value placeholder for a never-modified task', async () => {
    const w = await mount(detail({ lastModifiedOnUtc: null }))

    expect(w.text()).toContain('Last modified: —')
  })

  it('tells the page when the same task is re-read after a write', async () => {
    const w = await mount()
    expect(w.emitted('changed')).toBeUndefined()

    useTaskStore().current = detail({ status: { id: 'Completed', name: 'Completed', code: null } })
    await flushPromises()

    expect(w.emitted('changed')).toHaveLength(1)
  })
})
