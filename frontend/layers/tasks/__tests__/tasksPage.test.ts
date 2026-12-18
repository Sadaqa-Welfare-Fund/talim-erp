// @vitest-environment nuxt
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { defineComponent, h, ref } from 'vue'

// See UserMenu.test.ts: unmocked, the global auth middleware never settles here.
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, post: vi.fn(), put: vi.fn() }))
// Mounting on `/tasks` runs the global auth middleware: a signed-in caller with
// a grant passes it untouched.
mockNuxtImport('useOidcAuth', () => () => ({ loggedIn: { value: true }, currentProvider: { value: 'keycloak' } }))
mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: () => true,
  id: { value: 'u-me' },
  fetch: async () => {},
  permissions: { value: ['srm:tasks.manage'] },
}))

// `narrow` is below lg (the detail sheet), `phone` below md (the filters sheet,
// the docked New Task), as the page's media queries would answer.
const screen = vi.hoisted(() => ({ narrow: false, phone: false }))
mockNuxtImport('useMediaQuery', () => (q: string) => ref(q.includes('1023') ? screen.narrow : q.includes('767') ? screen.phone : false))

import TasksPage from '~~/layers/tasks/pages/tasks/index.vue'

const at = (day: number, hour = 12) => new Date(2026, 10, day, hour, 0).toISOString()

function row(id: string, dueAt: string, isOverdue = false) {
  return {
    id, title: `Task ${id}`, description: null, dueAt, taskType: null,
    priority: null, status: { id: 'Pending', name: 'Pending' }, assignee: null,
    isOverdue, isBlocked: false, partner: null, campaign: null, project: null, contact: null,
    tags: [], createdOnUtc: at(1),
  }
}

const PANE = { name: 'TaskPane', props: ['taskId'], template: '<div data-test="pane">{{ taskId }}</div>' }

/** The detail sheet: its header and body drawn in place while open. */
const SlideoverStub = defineComponent({
  name: 'USlideover',
  inheritAttrs: false,
  props: { open: Boolean },
  emits: ['update:open'],
  setup: (p, { slots, attrs }) => () => (p.open
    ? h('section', { 'data-test': attrs['data-test'] }, [slots.title?.(), slots.description?.(), slots.body?.()])
    : null),
})

let listItems: unknown[] = []

async function mountPage(path = '/tasks') {
  setActivePinia(createPinia())
  const w = await mountSuspended(TasksPage, {
    route: path,
    attachTo: document.body,
    global: {
      stubs: {
        TaskPane: PANE,
        TaskCreateModal: true,
        TaskFilters: true,
        TaskFiltersSheet: { template: '<div data-test="filters-sheet" />' },
        USlideover: SlideoverStub,
      },
    },
  })
  await flushPromises()
  return w
}

/** A URL write is a real navigation: it passes the (async) global middleware first. */
async function settle() {
  await new Promise((r) => setTimeout(r, 50))
  await flushPromises()
}

function listCalls() {
  return getMock.mock.calls.filter((c) => c[0] === '/api/tasks')
}

beforeEach(() => {
  screen.narrow = false
  screen.phone = false
  document.getElementById('app-action-bar')?.remove()
  getMock.mockReset()
  listItems = [row('late', at(20), true), row('soon', at(30))]
  getMock.mockImplementation((url: string) => {
    if (url === '/api/tasks') return Promise.resolve({ items: listItems, page: 1, pageSize: 20, totalCount: listItems.length, totalPages: 1 })
    if (url === '/api/tasks/statistics') return Promise.resolve({ total: 0, blocked: 0, overdue: 0, byStatus: [], byPriority: [], byType: [], byOwnerKind: [], withTag: [] })
    return Promise.resolve([])
  })
})

describe('/tasks', () => {
  it('opens on the caller’s own Open queue', async () => {
    await mountPage()

    expect(listCalls()[0]![1]).toMatchObject({ assigneeUserIds: ['u-me'], liveOnly: true })
  })

  it('offers the scope as two tabs', async () => {
    const w = await mountPage()

    expect(w.find('[data-test="tasks-scope-tabs"]').text()).toContain('Assigned to me')
    expect(w.find('[data-test="tasks-scope-tabs"]').text()).toContain('All tasks')
  })

  it('groups the Open list by due date', async () => {
    const w = await mountPage()

    expect(w.findAll('[data-test="task-group-label"]').map((h) => h.text())).toContain('Overdue')
  })

  it('selects the first row into the pane and the URL', async () => {
    const w = await mountPage()

    expect(w.find('[data-test="pane"]').text()).toBe('late')
    await settle()
    expect(useRouter().currentRoute.value.query.task).toBe('late')
  })

  it('opens the task a link names', async () => {
    const w = await mountPage('/tasks?task=soon')

    expect(w.find('[data-test="pane"]').text()).toBe('soon')
  })

  it('moves the pane to a picked row', async () => {
    const w = await mountPage()

    await w.findAll('[data-test="task-row"]')[1]!.trigger('click')

    expect(w.find('[data-test="pane"]').text()).toBe('soon')
    await settle()
    expect(useRouter().currentRoute.value.query.task).toBe('soon')
  })

  it('re-reads the list and hands the selection down the queue when the pane reports a change', async () => {
    const w = await mountPage()
    const before = listCalls().length
    listItems = [row('soon', at(30))]

    w.findComponent(PANE).vm.$emit('changed')
    await flushPromises()

    expect(listCalls().length).toBe(before + 1)
    expect(w.find('[data-test="pane"]').text()).toBe('soon')
  })

  it('filters the list from a stat tile and toggles it back off', async () => {
    const w = await mountPage()
    const tile = () => w.findAll('[data-test="tasks-stat"]').find((t) => t.text().includes('Overdue'))!
    expect(tile().attributes('aria-pressed')).toBe('false')

    await tile().trigger('click')
    await flushPromises()

    const { pageNumber: _p, pageSize: _s, ...sent } = listCalls().at(-1)![1]
    expect(sent).toEqual({ overdueOnly: true })
    expect(tile().attributes('aria-pressed')).toBe('true')

    await tile().trigger('click')
    await flushPromises()

    expect(listCalls().at(-1)![1]).toMatchObject({ assigneeUserIds: ['u-me'], liveOnly: true })
    expect(tile().attributes('aria-pressed')).toBe('false')
  })

  describe('below lg', () => {
    beforeEach(() => { screen.narrow = true })

    it('shows the list alone until a row is picked, then the task in a sheet with the way back and its place', async () => {
      const w = await mountPage()
      expect(w.find('[data-test="pane"]').exists()).toBe(false)
      expect(w.find('[data-test="task-sheet"]').exists()).toBe(false)

      await w.findAll('[data-test="task-row"]')[1]!.trigger('click')

      const sheet = w.find('[data-test="task-sheet"]')
      expect(sheet.find('[data-test="tasks-back"]').text()).toContain('All tasks')
      expect(sheet.find('[data-test="tasks-position"]').text()).toBe('2 of 2')
      expect(sheet.find('[data-test="pane"]').text()).toBe('soon')
    })

    it('closes the sheet on the way back, keeping the selection', async () => {
      const w = await mountPage()
      await w.findAll('[data-test="task-row"]')[1]!.trigger('click')

      await w.find('[data-test="tasks-back"]').trigger('click')

      expect(w.find('[data-test="task-sheet"]').exists()).toBe(false)
      expect(w.find('[data-test="task-row"][aria-current="true"]').text()).toContain('Task soon')
    })

    it('opens the task a link names straight in the sheet', async () => {
      const w = await mountPage('/tasks?task=soon')

      expect(w.find('[data-test="task-sheet"] [data-test="pane"]').text()).toBe('soon')
    })
  })

  describe('below md', () => {
    beforeEach(() => { screen.narrow = true; screen.phone = true })

    it('folds the filters into the sheet button', async () => {
      const w = await mountPage()

      expect(w.find('[data-test="filters-sheet"]').exists()).toBe(true)
      expect(w.find('[aria-label="Status"]').exists()).toBe(false)
      expect(w.findComponent({ name: 'TaskFilters' }).exists()).toBe(false)
    })

    it('docks New Task in the shell\'s action bar', async () => {
      const bar = document.createElement('div')
      bar.id = 'app-action-bar'
      document.body.appendChild(bar)

      const w = await mountPage()

      expect(bar.textContent).toContain('New Task')
      w.unmount()
    })
  })
})
