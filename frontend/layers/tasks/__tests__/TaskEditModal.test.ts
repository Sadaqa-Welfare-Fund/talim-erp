// @vitest-environment nuxt
import { afterEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { ok, fail } from '~~/layers/shared/types/store-result'

// Unmocked, the global auth middleware never settles here (see UserMenu.test.ts).
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useOidcAuth', () => () => ({ loggedIn: { value: true }, currentProvider: { value: 'keycloak' } }))
mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: () => true,
  id: { value: 'u-me' },
  fetch: async () => {},
  permissions: { value: ['srm:tasks.manage'] },
}))
mockNuxtImport('useApi', () => () => ({ get: vi.fn(async () => ({ items: [], page: 1, pageSize: 100, totalCount: 0, totalPages: 0 })) }))
const toastSuccess = vi.hoisted(() => vi.fn())
mockNuxtImport('useAppToast', () => () => ({ success: toastSuccess, error: vi.fn() }))

const updateMock = vi.hoisted(() => vi.fn())
vi.mock('~~/layers/tasks/stores/useTaskStore', () => ({
  useTaskStore: () => ({ update: updateMock, loading: false }),
}))
vi.mock('~~/layers/shared/composables/useCataloguesStore', () => ({
  useCataloguesStore: () => ({
    ensureLoaded: vi.fn(),
    options: (key: string) => key === 'taskPriority'
      ? [{ id: 'Medium', name: 'Medium', code: null }, { id: 'High', name: 'High', code: null }]
      : key === 'taskType' ? [{ id: 'tt1', name: 'Call', code: null }] : [],
    optionsWith: () => [],
  }),
}))

import TaskEditModal from '~~/layers/tasks/components/TaskEditModal.vue'
import type { TaskDetail } from '~~/layers/tasks/types/task'

function task(overrides: Partial<TaskDetail> = {}): TaskDetail {
  return {
    id: 't1',
    title: 'Call the partner',
    description: 'Ask about the report',
    dueAt: '2026-08-05T14:00:00.000Z',
    taskType: { id: 'tt1', name: 'Call', code: null },
    priority: { id: 'High', name: 'High', code: null },
    status: { id: 'Pending', name: 'Pending', code: null },
    assignee: { id: 'u1', name: 'Ana Silva' },
    isOverdue: false,
    isBlocked: false,
    partner: null,
    campaign: null,
    project: { id: 'p1', name: 'Water wells' },
    contact: null,
    tags: [{ id: 'g1', name: 'Urgent-ish', code: null }],
    createdOnUtc: '2026-08-01T10:00:00Z',
    blockReason: null,
    blockedBy: null,
    blockedOnUtc: null,
    completedOnUtc: null,
    cancellationReason: null,
    cancelledBy: null,
    cancelledOnUtc: null,
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    ...overrides,
  } as TaskDetail
}

async function mountOpen(t: TaskDetail = task()) {
  setActivePinia(createPinia())
  Element.prototype.scrollIntoView = vi.fn()
  const wrapper = await mountSuspended(TaskEditModal, {
    props: { visible: true, task: t },
    attachTo: document.body,
  })
  await flushPromises()
  return wrapper
}

const titleInput = () => document.body.querySelector<HTMLInputElement>('[data-test="task-edit-title"] input, input[data-test="task-edit-title"]')!
const save = async () => {
  ;[...document.body.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Save changes')!.click()
  await flushPromises()
}
const text = () => document.body.textContent ?? ''
async function typeTitle(value: string) {
  const input = titleInput()
  input.value = value
  input.dispatchEvent(new Event('input', { bubbles: true }))
  await flushPromises()
}

afterEach(() => {
  updateMock.mockReset()
  toastSuccess.mockReset()
  document.body.innerHTML = ''
})

describe('TaskEditModal', () => {
  it('opens prefilled with the task, the assignee by name and the owner read-only', async () => {
    await mountOpen()

    expect(titleInput().value).toBe('Call the partner')
    expect(document.body.querySelector('textarea')!.value).toBe('Ask about the report')
    expect([...document.body.querySelectorAll('input')].map((i) => i.value)).toContain('Ana Silva')
    expect(document.body.querySelector('[data-test="task-edit-owner"]')?.textContent).toContain('Water wells')
  })

  it('saves the full replace with the unchanged fields and the current owner', async () => {
    updateMock.mockResolvedValue(ok(task({ title: 'Call them again' })))
    const wrapper = await mountOpen()

    await typeTitle('Call them again')
    await save()

    expect(updateMock).toHaveBeenCalledWith('t1', {
      title: 'Call them again',
      dueAt: '2026-08-05T14:00:00.000Z',
      taskTypeId: 'tt1',
      assigneeUserId: 'u1',
      priority: 'High',
      description: 'Ask about the report',
      partnerId: null,
      campaignId: null,
      projectId: 'p1',
      contactId: null,
      tagIds: ['g1'],
    })
    expect(wrapper.emitted('update:visible')?.at(-1)).toEqual([false])
    expect(toastSuccess).toHaveBeenCalled()
  })

  it('refuses an empty title before sending', async () => {
    await mountOpen()

    await typeTitle('   ')
    await save()

    expect(text()).toContain('Title is required')
    expect(updateMock).not.toHaveBeenCalled()
  })

  it('keeps the modal and the draft when the server refuses', async () => {
    updateMock.mockResolvedValue(fail('Conflict'))
    const wrapper = await mountOpen()

    await typeTitle('My draft')
    await save()

    expect(updateMock).toHaveBeenCalled()
    expect(wrapper.emitted('update:visible')).toBeUndefined()
    expect(titleInput().value).toBe('My draft')
  })
})
