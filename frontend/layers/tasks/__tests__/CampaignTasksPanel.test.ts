// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true, id: { value: 'u1' } }))

import CampaignTasksPanel from '~~/layers/tasks/components/CampaignTasksPanel.vue'

const CREATE_STUB = { props: ['campaignId', 'campaignName', 'visible'], template: '<div data-test="task-create" />' }

function taskPage(overrides: Record<string, unknown> = {}) {
  return { items: [], page: 1, pageSize: 5, totalCount: 0, totalPages: 0, ...overrides }
}

const TASK_ROW = {
  id: 't1',
  title: 'Confirm venue',
  description: null,
  tags: [],
  assignee: { id: 'u1', name: 'Amina' },
  priority: { id: 'Urgent', name: 'Urgent' },
  status: { id: 'Cancelled', name: 'Cancelled' },
  dueAt: '2026-10-01T12:00:00Z',
  isOverdue: false,
  isBlocked: false,
}

async function mountPanel() {
  setActivePinia(createPinia())
  const wrapper = await mountSuspended(CampaignTasksPanel, {
    props: { campaignId: 'c1', campaignName: 'Spring Drive' },
    global: { stubs: { TaskCreateModal: CREATE_STUB } },
  })
  await flushPromises()
  return wrapper
}

beforeEach(() => {
  getMock.mockReset()
  getMock.mockImplementation((url: string) =>
    url === '/api/tasks' ? Promise.resolve(taskPage({ items: [TASK_ROW], totalCount: 1, totalPages: 1 })) : Promise.resolve({}),
  )
})

describe('CampaignTasksPanel', () => {
  it('links the title to the task selected on the tasks screen', async () => {
    const wrapper = await mountPanel()
    expect(wrapper.find('tbody a').attributes('href')).toBe('/tasks?task=t1')
  })

  it('renders on the AppDataTable adapter', async () => {
    const wrapper = await mountPanel()
    expect(wrapper.find('.app-data-table').exists()).toBe(true)
  })

  it('renders a row with the task title, assignee, priority and status', async () => {
    const wrapper = await mountPanel()
    const body = wrapper.find('tbody').text()
    expect(body).toContain('Confirm venue')
    expect(body).toContain('Amina')
    expect(body).toContain('Urgent')
    expect(body).toContain('Cancelled')
  })

  it('dims a cancelled row', async () => {
    const wrapper = await mountPanel()
    expect(wrapper.findAll('tbody tr')[0]!.classes()).toContain('opacity-55')
  })

  it('renders the empty state when there are no tasks', async () => {
    getMock.mockImplementation((url: string) =>
      url === '/api/tasks' ? Promise.resolve(taskPage()) : Promise.resolve({}),
    )
    const wrapper = await mountPanel()
    expect(wrapper.text()).toContain('No tasks')
    expect(wrapper.text()).toContain('This campaign has no tasks on record.')
  })
})
