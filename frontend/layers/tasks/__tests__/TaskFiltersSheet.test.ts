// @vitest-environment nuxt
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'
import { flushPromises } from '@vue/test-utils'
import { defineComponent, h } from 'vue'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
const getMock = vi.hoisted(() => vi.fn())
const access = vi.hoisted(() => ({ id: { value: 'u-me' as string | null } }))
mockNuxtImport('useApi', () => () => ({ get: getMock }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true, id: access.id }))
mockNuxtImport('useCataloguesStore', () => () => ({ ensureLoaded: vi.fn(), options: () => [], resolve: (_: string, id: string) => id }))

import TaskFiltersSheet from '~~/layers/tasks/components/TaskFiltersSheet.vue'
import { OPEN_STATUS, useTasksListStore } from '~~/layers/tasks/stores/useTasksListStore'

/** The sheet, its slots drawn in place while open. */
const SlideoverStub = defineComponent({
  name: 'USlideover',
  props: { open: Boolean, title: String, side: String },
  emits: ['update:open'],
  setup: (p, { slots }) => () => h('div', [
    slots.default?.(),
    p.open ? h('section', { 'data-test': 'sheet', 'data-side': p.side }, [h('h2', p.title), slots.body?.(), slots.footer?.()]) : null,
  ]),
})

type Filters = Partial<Pick<ReturnType<typeof useTasksListStore>,
  'scope' | 'search' | 'status' | 'priority' | 'taskTypeIds' | 'tagIds' | 'blocked' | 'overdueOnly' | 'dueFrom' | 'dueTo'>>

async function mountSheet(filters: Filters = {}) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const store = useTasksListStore()
  Object.assign(store, filters)
  const wrapper = await mountSuspended(TaskFiltersSheet, {
    global: { plugins: [pinia], stubs: { USlideover: SlideoverStub, TaskFilterFields: { template: '<div data-test="fields" />' } } },
  })
  return { wrapper, store }
}
type Wrapper = Awaited<ReturnType<typeof mountSheet>>['wrapper']

const trigger = (w: Wrapper) => w.find('[data-test="task-filters-phone-trigger"]')

async function open(w: Wrapper) {
  await trigger(w).trigger('click')
  await flushPromises()
  return w.find('[data-test="sheet"]')
}

const listCalls = () => getMock.mock.calls.filter(([path]) => path === '/api/tasks')

beforeEach(() => {
  access.id.value = 'u-me'
  getMock.mockReset()
  getMock.mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 1 })
})

describe('TaskFiltersSheet', () => {
  it('is an icon button named for a screen reader, counting nothing at the defaults', async () => {
    const { wrapper } = await mountSheet({ search: 'bank' })

    expect(trigger(wrapper).text()).toBe('')
    expect(trigger(wrapper).attributes('aria-label')).toBe('Filters')
  })

  it('counts every sheet filter off its default, scope only when it leaves the caller\'s queue', async () => {
    const { wrapper } = await mountSheet({
      scope: 'all', status: 'Pending', priority: 'High', taskTypeIds: ['t'], tagIds: ['g'],
      blocked: true, overdueOnly: true, dueFrom: '2026-11-01', dueTo: '2026-11-30',
    })

    expect(trigger(wrapper).attributes('aria-label')).toBe('Filters, 9 active')
    expect(wrapper.find('[data-test="task-filters-phone-count"]').text()).toBe('9')
  })

  it('does not count the scope for a caller who has no queue of their own', async () => {
    access.id.value = null
    const { wrapper } = await mountSheet({ scope: 'all' })

    expect(trigger(wrapper).attributes('aria-label')).toBe('Filters')
  })

  it('opens a bottom sheet holding scope, status, priority and the advanced fields', async () => {
    const { wrapper } = await mountSheet()

    const sheet = await open(wrapper)

    expect(sheet.attributes('data-side')).toBe('bottom')
    expect(sheet.find('[data-test="task-filters-scope"]').exists()).toBe(true)
    expect(sheet.find('[data-test="task-filters-status"]').exists()).toBe(true)
    expect(sheet.find('[data-test="task-filters-priority"]').exists()).toBe(true)
    expect(sheet.find('[data-test="fields"]').exists()).toBe(true)
  })

  it('clears every sheet filter in one read and keeps the search', async () => {
    const { wrapper, store } = await mountSheet({ search: 'bank', scope: 'all', priority: 'High', overdueOnly: true })
    const sheet = await open(wrapper)

    await sheet.find('[data-test="task-filters-clear-all"]').trigger('click')
    await flushPromises()

    expect(listCalls()).toHaveLength(1)
    expect(store.status).toBe(OPEN_STATUS)
    const { pageNumber: _p, pageSize: _s, ...sent } = listCalls()[0]![1]
    expect(sent).toEqual({ search: 'bank', assigneeUserIds: ['u-me'], liveOnly: true })
  })

  it('closes on Show tasks', async () => {
    const { wrapper } = await mountSheet()
    const sheet = await open(wrapper)

    await sheet.find('[data-test="task-filters-done"]').trigger('click')

    expect(wrapper.find('[data-test="sheet"]').exists()).toBe(false)
  })
})
