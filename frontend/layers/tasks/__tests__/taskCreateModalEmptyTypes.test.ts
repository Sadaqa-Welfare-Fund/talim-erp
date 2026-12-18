/**
 * Change 5 of the inline catalogue create (2026-11-30): an EMPTY task type catalogue no longer blocks a catalogue
 * manager. The type field is a `CatalogueSelect`, which creates a missing type for anyone holding
 * `srm:catalogues.manage` — so disabling it for them would hide the one way out. Everyone else still meets the
 * disabled field and the reason, since a task cannot exist without a type.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mount } from '@vue/test-utils'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'
import { computed, defineComponent, h } from 'vue'

const granted = vi.hoisted(() => new Set<string>())
const taskTypes = vi.hoisted(() => ({ value: [] as { id: string, name: string }[] }))

mockNuxtImport('useApi', () => () => ({ get: vi.fn().mockResolvedValue([]), post: vi.fn(), put: vi.fn(), del: vi.fn() }))
mockNuxtImport('useAppToast', () => () => ({ success: vi.fn(), error: vi.fn(), info: vi.fn(), warn: vi.fn() }))
mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: (key: string) => granted.has(key),
  id: computed(() => 'u-me'),
  displayName: computed(() => 'Ana Silva'),
}))

vi.mock('~~/layers/shared/composables/useCataloguesStore', () => ({
  useCataloguesStore: () => ({
    ensureLoaded: vi.fn(),
    options: (key: string) => (key === 'taskType' ? taskTypes.value : []),
    optionsWith: () => [],
  }),
}))

import TaskCreateModal from '~~/layers/tasks/components/TaskCreateModal.vue'

const Passthrough = defineComponent({ setup: (_, { slots }) => () => h('div', slots.body?.()) })

function mountModal() {
  return mount(TaskCreateModal, {
    props: { visible: true, partnerId: 'p1', partnerName: 'Acme Relief' },
    shallow: true,
    global: { stubs: { UModal: Passthrough } },
  })
}

function typeField(wrapper: ReturnType<typeof mountModal>) {
  return wrapper.findAllComponents({ name: 'CatalogueSelect' }).find(c => c.props('catalogue') === 'taskType')!
}

beforeEach(() => {
  setActivePinia(createPinia())
  granted.clear()
  taskTypes.value = []
})

describe('TaskCreateModal — an empty task type catalogue', () => {
  it('keeps the type field disabled, with the reason, for a caller who cannot create one', () => {
    const wrapper = mountModal()

    expect(typeField(wrapper).props('disabled')).toBe(true)
    expect(wrapper.text()).toContain('No task types have been configured yet')
  })

  it('leaves the type field open to a catalogue manager, who can type one in', () => {
    granted.add('srm:catalogues.manage')
    const wrapper = mountModal()

    expect(typeField(wrapper).props('disabled')).toBe(false)
    expect(wrapper.text()).not.toContain('No task types have been configured yet')
    expect(wrapper.text()).toContain('Type a name to add one')
  })

  it('says nothing about an empty catalogue once a type exists', () => {
    taskTypes.value = [{ id: 'tt-1', name: 'Follow-up' }]
    const wrapper = mountModal()

    expect(typeField(wrapper).props('disabled')).toBe(false)
    expect(wrapper.text()).not.toContain('Type a name to add one')
  })
})
