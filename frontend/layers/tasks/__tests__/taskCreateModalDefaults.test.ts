/**
 * Creating a task from a calendar day: the opener presets the due instant and
 * the assignee. Defaults only — both stay editable — and they are re-applied on
 * every open, because `onShow` resets the form from `blankForm()`.
 *
 * The assignee needs its NAME as well as its id: `UserPicker` builds what it
 * shows from `initial` once, never from the model, so an id alone would leave
 * the field visibly empty while the task still went to that user.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mount } from '@vue/test-utils'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'
import { computed, defineComponent, h } from 'vue'

mockNuxtImport('useApi', () => () => ({ get: vi.fn().mockResolvedValue([]), post: vi.fn(), put: vi.fn(), del: vi.fn() }))
mockNuxtImport('useAppToast', () => () => ({ success: vi.fn(), error: vi.fn(), info: vi.fn(), warn: vi.fn() }))
mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: () => true,
  id: computed(() => 'u-me'),
  displayName: computed(() => 'Ana Silva'),
}))

vi.mock('~~/layers/shared/composables/useCataloguesStore', () => ({
  useCataloguesStore: () => ({ ensureLoaded: vi.fn(), options: () => [], optionsWith: () => [] }),
}))

import TaskCreateModal from '~~/layers/tasks/components/TaskCreateModal.vue'

/** The modal's body in place, plus a way to fire `@enter` — an open. */
const ModalStub = defineComponent({
  name: 'UModal',
  emits: ['enter'],
  setup: (_, { slots, emit }) => () => h('div', [
    h('button', { 'data-test': 'open', 'onClick': () => emit('enter') }),
    slots.body?.(),
  ]),
})

const DUE = new Date(2026, 11, 9, 17, 0)
const ME = { id: 'u-me', name: 'Ana Silva' }

function mountModal(props: Record<string, unknown> = {}) {
  return mount(TaskCreateModal, {
    props: { visible: true, ...props },
    shallow: true,
    global: { stubs: { UModal: ModalStub } },
  })
}

type W = ReturnType<typeof mountModal>
const picker = (w: W) => w.findComponent({ name: 'UserPicker' })
const due = (w: W) => w.findComponent({ name: 'AppDatePicker' })

async function open(w: W) {
  await w.find('[data-test="open"]').trigger('click')
}

beforeEach(() => { setActivePinia(createPinia()) })

describe('TaskCreateModal defaults', () => {
  it('seeds the due instant and the assignee on open, showing the assignee by name', async () => {
    const w = mountModal({ defaultDueAt: DUE, defaultAssignee: ME })
    await open(w)

    expect(due(w).props('modelValue')).toEqual(DUE)
    expect(picker(w).props('userId')).toBe('u-me')
    expect(picker(w).props('initial')).toEqual(ME)
  })

  it('leaves both editable — a changed value is kept', async () => {
    const w = mountModal({ defaultDueAt: DUE, defaultAssignee: ME })
    await open(w)

    const later = new Date(2026, 11, 10, 9, 0)
    due(w).vm.$emit('update:modelValue', later)
    picker(w).vm.$emit('update:userId', 'u-other')
    await w.vm.$nextTick()

    expect(due(w).props('modelValue')).toEqual(later)
    expect(picker(w).props('userId')).toBe('u-other')
  })

  it('re-seeds on every open, from the defaults current at that moment', async () => {
    const w = mountModal({ defaultDueAt: DUE, defaultAssignee: ME })
    await open(w)
    picker(w).vm.$emit('update:userId', 'u-other')

    const next = new Date(2026, 11, 12, 17, 0)
    await w.setProps({ defaultDueAt: next })
    await open(w)

    expect(due(w).props('modelValue')).toEqual(next)
    expect(picker(w).props('userId')).toBe('u-me')
  })

  it('keeps today\'s empty form when no defaults are passed', async () => {
    const w = mountModal()
    await open(w)

    expect(due(w).props('modelValue')).toBeNull()
    expect(picker(w).props('userId')).toBeUndefined()
    expect(picker(w).props('initial')).toBeNull()
  })
})
