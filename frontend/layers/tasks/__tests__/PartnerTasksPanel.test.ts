// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { ref } from 'vue'

// The identity layer's `auth.global` route middleware runs on every mounted
// route and, unmocked, calls the real `useAuth()` — which in this
// nuxt-environment sandbox never settles, hanging the whole file's
// `beforeAll` (see UserMenu.test.ts for the same fix).
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true, id: { value: 'u1' } }))

// `phone` is below md: the roster becomes a list of tappable rows.
const screen = vi.hoisted(() => ({ phone: false }))
mockNuxtImport('useMediaQuery', () => (q: string) => ref(q.includes('767') ? screen.phone : false))
const navigateMock = vi.hoisted(() => vi.fn())
mockNuxtImport('navigateTo', () => navigateMock)

import PartnerTasksPanel from '~~/layers/tasks/components/PartnerTasksPanel.vue'

const CREATE_STUB = {
  props: ['partnerId', 'partnerName', 'visible'],
  template: '<div data-test="task-create" />',
}

function taskPage(overrides: Record<string, unknown> = {}) {
  return { items: [], page: 1, pageSize: 5, totalCount: 0, totalPages: 0, ...overrides }
}

const TASK_ROW = {
  id: 't1',
  title: 'Follow up on renewal',
  description: null,
  tags: [],
  assignee: { id: 'u1', name: 'Amina' },
  priority: { id: 'High', name: 'High' },
  status: { id: 'Cancelled', name: 'Cancelled' },
  dueAt: '2026-10-01T12:00:00Z',
  isOverdue: false,
  isBlocked: false,
}

async function mountPanel() {
  setActivePinia(createPinia())
  const wrapper = await mountSuspended(PartnerTasksPanel, {
    props: { partnerId: 'p1', partnerName: 'Acme' },
    global: { stubs: { TaskCreateModal: CREATE_STUB } },
  })
  await flushPromises()
  return wrapper
}

beforeEach(() => {
  screen.phone = false
  navigateMock.mockReset()
  getMock.mockReset()
  getMock.mockImplementation((url: string) =>
    url === '/api/tasks' ? Promise.resolve(taskPage({ items: [TASK_ROW], totalCount: 1, totalPages: 1 })) : Promise.resolve({}),
  )
})

describe('PartnerTasksPanel', () => {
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
    expect(body).toContain('Follow up on renewal')
    expect(body).toContain('Amina')
    expect(body).toContain('High')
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
    expect(wrapper.text()).toContain('This partner has no tasks on record.')
  })

  // The reason is the only place a caller learns why Create is off, and a
  // disabled button never fires the events a tooltip needs.
  it('a blocked Create Task sits behind a focusable trigger that carries the reason', async () => {
    setActivePinia(createPinia())
    const wrapper = await mountSuspended(PartnerTasksPanel, {
      props: { partnerId: 'p1', partnerName: 'Acme', createBlockedReason: 'Partner is archived' },
      global: { stubs: { TaskCreateModal: CREATE_STUB } },
    })
    await flushPromises()
    const trigger = wrapper.find('[data-test="disabled-reason-trigger"]')
    expect(trigger.attributes('tabindex')).toBe('0')
    expect(trigger.find('button').attributes('disabled')).toBeDefined()
    expect(trigger.text()).toContain('Partner is archived')
  })
})


describe('PartnerTasksPanel — the whole row opens the task', () => {
  it('opens the task from a click anywhere on the row', async () => {
    const wrapper = await mountPanel()
    await wrapper.findAll('tbody tr')[0]!.trigger('click')
    expect(navigateMock).toHaveBeenCalledWith('/tasks?task=t1')
  })
})

describe('PartnerTasksPanel on a phone', () => {
  beforeEach(() => { screen.phone = true })

  it('lists tasks as rows, not a table', async () => {
    const wrapper = await mountPanel()
    expect(wrapper.find('table').exists()).toBe(false)
    expect(wrapper.findAll('[data-testid="task-phone-row"]')).toHaveLength(1)
  })

  it('makes the row a link to the task, carrying title, status and assignee', async () => {
    const wrapper = await mountPanel()
    const row = wrapper.find('[data-testid="task-phone-row"]')
    expect(row.element.tagName).toBe('A')
    expect(row.attributes('href')).toBe('/tasks?task=t1')
    expect(row.text()).toContain('Follow up on renewal')
    expect(row.text()).toContain('Cancelled')
    expect(row.text()).toContain('Amina')
  })

  it('dims a cancelled row', async () => {
    const wrapper = await mountPanel()
    expect(wrapper.find('[data-testid="task-phone-row"]').classes()).toContain('opacity-55')
  })
})
