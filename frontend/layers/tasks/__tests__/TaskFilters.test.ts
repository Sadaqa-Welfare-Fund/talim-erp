// @vitest-environment nuxt
import { afterEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

// See UserMenu.test.ts: unmocked, the global auth middleware never settles here.
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const getMock = vi.hoisted(() => vi.fn(async () => ({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })))
mockNuxtImport('useApi', () => () => ({ get: getMock }))
mockNuxtImport('useCataloguesStore', () => () => ({ ensureLoaded: vi.fn(), options: () => [] }))

import TaskFilters from '~~/layers/tasks/components/TaskFilters.vue'

/**
 * The advanced-filter popover live-applies: each control change is one list
 * request carrying the same query params the endpoint has always received.
 * Everything it renders is portalled, so it is looked up in `document.body`.
 */
async function mountOpen() {
  setActivePinia(createPinia())
  const wrapper = await mountSuspended(TaskFilters, { attachTo: document.body })
  await wrapper.find('button').trigger('click')
  await flushPromises()
  return wrapper
}

const lastParams = () => (getMock.mock.calls.at(-1) as unknown[] | undefined)?.[1] as Record<string, unknown>
const panelOpen = () => document.body.textContent?.includes('Due window') ?? false

afterEach(() => {
  getMock.mockClear()
  document.body.innerHTML = ''
})

describe('TaskFilters', () => {
  it('sends a picked From day as a local yyyy-mm-dd dueFrom, and stays open', async () => {
    await mountOpen()
    document.body.querySelector<HTMLElement>('[data-test="date-picker-trigger"]')!.click()
    await flushPromises()

    const cell = [...document.body.querySelectorAll<HTMLElement>('[data-reka-calendar-cell-trigger]')]
      .find((c) => c.textContent?.trim() === '17' && !c.hasAttribute('data-outside-view'))!
    cell.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true }))
    cell.click()
    await flushPromises()

    const now = new Date()
    const expected = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-17`
    expect(lastParams()).toMatchObject({ dueFrom: expected })
    expect(panelOpen()).toBe(true)
  })

  it('Clear on the From picker drops dueFrom from the request', async () => {
    await mountOpen()
    document.body.querySelector<HTMLElement>('[data-test="date-picker-trigger"]')!.click()
    await flushPromises()
    document.body.querySelector<HTMLElement>('[data-test="date-picker-today"]')!.click()
    await flushPromises()
    expect(lastParams()).toHaveProperty('dueFrom')

    document.body.querySelector<HTMLElement>('[data-test="date-picker-trigger"]')!.click()
    await flushPromises()
    document.body.querySelector<HTMLElement>('[data-test="date-picker-clear"]')!.click()
    await flushPromises()
    expect(lastParams()).not.toHaveProperty('dueFrom')
  })

  it('the Overdue only switch, reached by its label, requests overdueOnly', async () => {
    await mountOpen()
    document.body.querySelector<HTMLElement>('label[for="tasks-overdue-only"]')!.click()
    await flushPromises()

    expect(lastParams()).toMatchObject({ overdueOnly: true })
  })
})
