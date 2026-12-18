// @vitest-environment nuxt
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { defineComponent } from 'vue'
import { createPinia, setActivePinia } from 'pinia'

// See UserMenu.test.ts: unmocked, the global auth middleware never settles here.
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const successToast = vi.hoisted(() => vi.fn())
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true }))
mockNuxtImport('useApi', () => () => ({ get: vi.fn(), post: vi.fn(), put: vi.fn() }))
mockNuxtImport('useAppToast', () => () => ({ success: successToast, error: vi.fn(), info: vi.fn(), warn: vi.fn() }))

import TaskStatusActions from '~~/layers/tasks/components/TaskStatusActions.vue'
import { useTaskStore } from '~~/layers/tasks/stores/useTaskStore'
import type { TaskDetail } from '~~/layers/tasks/types/task'

interface Item { label: string, onSelect: () => void }

/**
 * The menu is stubbed to read its `items` as data (see
 * PartnerStatusActions.test.ts); the reason popover is the real UPopover,
 * because whether picking Cancel OPENS it — and whether confirming closes
 * it — is the behaviour under test. Its panel is portalled to `document.body`.
 */
const DropdownMenuStub = defineComponent({
  name: 'UDropdownMenu',
  props: { items: { type: Array, default: () => [] } },
  setup: (_props, { slots }) => () => slots.default?.(),
})

const reasonField = () => document.body.querySelector<HTMLTextAreaElement>('#task-status-reason')

async function mountActions(status = 'InProgress') {
  const pinia = createPinia()
  setActivePinia(pinia)
  const task = { id: 't1', title: 'Call the partner', status: { id: status, name: status, code: null }, isBlocked: false } as unknown as TaskDetail
  const changeStatus = vi.spyOn(useTaskStore(), 'changeStatus').mockResolvedValue({ isSuccess: true, data: task } as never)
  const wrapper = await mountSuspended(TaskStatusActions, {
    props: { task },
    global: { plugins: [pinia], stubs: { UDropdownMenu: DropdownMenuStub } },
    attachTo: document.body,
  })
  const items = () => (wrapper.findComponent(DropdownMenuStub).props('items') as (Item | Item[])[]).flat()
  /** Picks a menu entry as a click on it would, then lets a deferred open land. */
  const choose = async (label: string) => {
    items().find((i) => i.label === label)!.onSelect()
    await new Promise((r) => setTimeout(r, 0))
    await flushPromises()
  }
  return { wrapper, changeStatus, items, choose }
}

beforeEach(() => successToast.mockReset())
afterEach(() => { document.body.innerHTML = '' })

describe('TaskStatusActions', () => {
  it('offers the moves legal from the current status', async () => {
    expect((await mountActions('InProgress')).items().map((i) => i.label)).toEqual(['Complete', 'Cancel'])
  })

  it('applies a move without a reason straight away', async () => {
    const { changeStatus, choose } = await mountActions('InProgress')

    await choose('Complete')

    expect(changeStatus).toHaveBeenCalledWith('t1', 'Completed', undefined)
    expect(reasonField()).toBeNull()
  })

  it('asks for the reason before cancelling', async () => {
    const { changeStatus, choose } = await mountActions('InProgress')

    await choose('Cancel')

    expect(reasonField()).not.toBeNull()
    expect(changeStatus).not.toHaveBeenCalled()
  })

  it('sends the reason and closes the panel on confirm', async () => {
    const { changeStatus, choose } = await mountActions('InProgress')
    await choose('Cancel')
    const field = reasonField()!
    field.value = '  Duplicate  '
    field.dispatchEvent(new Event('input'))
    await flushPromises()

    const buttons = [...document.body.querySelectorAll<HTMLButtonElement>('[data-slot="content"] button')]
    buttons.find((b) => b.textContent?.trim() === 'Cancel' && b !== buttons[0])!.click()
    await flushPromises()

    expect(changeStatus).toHaveBeenCalledWith('t1', 'Cancelled', 'Duplicate')
    expect(successToast).toHaveBeenCalledWith('Task cancelled', 'Call the partner')
    expect(reasonField()).toBeNull()
  })

  it('closes the panel without sending on its own Cancel', async () => {
    const { changeStatus, choose } = await mountActions('InProgress')
    await choose('Cancel')

    const [dismiss] = [...document.body.querySelectorAll<HTMLButtonElement>('[data-slot="content"] button')]
    dismiss!.click()
    await flushPromises()

    expect(reasonField()).toBeNull()
    expect(changeStatus).not.toHaveBeenCalled()
  })
})
