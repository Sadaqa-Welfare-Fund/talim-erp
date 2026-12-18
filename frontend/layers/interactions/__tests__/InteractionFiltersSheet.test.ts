// @vitest-environment nuxt
/**
 * The interaction feed's filters on a phone: a square button beside the module
 * chips, counting what is set, opening a bottom sheet with the person, the
 * action and the happened-between window. Picks stay in the sheet until Show
 * actions applies them with one fetch; closing any other way throws them out.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'
import { flushPromises } from '@vue/test-utils'
import { defineComponent, h } from 'vue'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import InteractionFiltersSheet from '~~/layers/interactions/components/InteractionFiltersSheet.vue'
import { useInteractionFeedStore } from '~~/layers/interactions/stores/useInteractionFeedStore'

const SlideoverStub = defineComponent({
  name: 'USlideover',
  props: { open: Boolean, title: String, side: String },
  emits: ['update:open'],
  setup: (p, { slots, emit }) => () => h('div', [
    slots.default?.(),
    p.open
      ? h('section', { 'data-test': 'sheet', 'data-side': p.side }, [
          h('button', { 'data-test': 'dismiss', onClick: () => emit('update:open', false) }),
          slots.body?.(),
          slots.footer?.(),
        ])
      : null,
  ]),
})

const UserStub = defineComponent({
  name: 'UserPicker',
  props: { userId: String, label: String },
  emits: ['update:userId'],
  setup: (p, { emit }) => () => h('button', {
    'data-test': 'person',
    'data-value': p.userId ?? '',
    onClick: () => emit('update:userId', 'u7'),
  }, p.label),
})

const SelectStub = defineComponent({
  name: 'USelectMenu',
  props: { modelValue: [String, null] },
  emits: ['update:modelValue'],
  setup: (p, { emit }) => () => h('button', {
    'data-test': 'action',
    'data-value': p.modelValue ?? '',
    onClick: () => emit('update:modelValue', 'Approved'),
  }),
})

type Store = ReturnType<typeof useInteractionFeedStore>
type Filters = Partial<Pick<Store, 'actorUserId' | 'action' | 'from' | 'to' | 'entityTypes'>>

async function mountSheet(filters: Filters = {}) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const store = useInteractionFeedStore()
  Object.assign(store, filters)
  const wrapper = await mountSuspended(InteractionFiltersSheet, {
    global: {
      plugins: [pinia],
      stubs: { USlideover: SlideoverStub, UserPicker: UserStub, USelectMenu: SelectStub },
    },
  })
  return { wrapper, store }
}
type Wrapper = Awaited<ReturnType<typeof mountSheet>>['wrapper']

async function open(w: Wrapper) {
  await w.find('[data-test="interaction-filters-phone-trigger"]').trigger('click')
  await flushPromises()
}

const feedCalls = () => getMock.mock.calls.filter((c) => c[0] === '/api/interactions')

beforeEach(() => {
  getMock.mockReset()
  getMock.mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })
})

describe('InteractionFiltersSheet', () => {
  it('counts the person, the action and the window on its button, not the modules', async () => {
    const { wrapper } = await mountSheet({ actorUserId: 'u1', action: 'Approved', from: new Date(2026, 10, 1), entityTypes: ['Tasks'] })

    const trigger = wrapper.find('[data-test="interaction-filters-phone-trigger"]')
    expect(trigger.text()).toBe('3')
    expect(trigger.attributes('aria-label')).toBe('Filters, 3 active')
  })

  it('shows no count when nothing is set', async () => {
    const { wrapper } = await mountSheet()

    const trigger = wrapper.find('[data-test="interaction-filters-phone-trigger"]')
    expect(trigger.text()).toBe('')
    expect(trigger.attributes('aria-label')).toBe('Filters')
  })

  it('opens from the bottom, seeded with what is applied', async () => {
    const { wrapper } = await mountSheet({ actorUserId: 'u1', action: 'Created' })

    await open(wrapper)

    expect(wrapper.find('[data-test="sheet"]').attributes('data-side')).toBe('bottom')
    expect(wrapper.find('[data-test="person"]').attributes('data-value')).toBe('u1')
    expect(wrapper.find('[data-test="action"]').attributes('data-value')).toBe('Created')
  })

  it('holds picks until Show actions, then applies them with one fetch', async () => {
    const { wrapper, store } = await mountSheet()
    await open(wrapper)

    await wrapper.find('[data-test="person"]').trigger('click')
    await wrapper.find('[data-test="action"]').trigger('click')
    expect(store.actorUserId).toBeNull()
    expect(feedCalls()).toHaveLength(0)

    await wrapper.find('[data-test="sheet-apply"]').trigger('click')
    await flushPromises()

    expect(store.actorUserId).toBe('u7')
    expect(store.action).toBe('Approved')
    expect(feedCalls()).toHaveLength(1)
    expect(wrapper.find('[data-test="sheet"]').exists()).toBe(false)
  })

  it('throws picks out when the sheet closes another way', async () => {
    const { wrapper, store } = await mountSheet()
    await open(wrapper)
    await wrapper.find('[data-test="person"]').trigger('click')

    await wrapper.find('[data-test="dismiss"]').trigger('click')
    await open(wrapper)

    expect(store.actorUserId).toBeNull()
    expect(wrapper.find('[data-test="person"]').attributes('data-value')).toBe('')
  })

  it('clears the sheet but leaves the modules alone', async () => {
    const { wrapper, store } = await mountSheet({ actorUserId: 'u1', action: 'Created', to: new Date(2026, 10, 30), entityTypes: ['Tasks'] })
    await open(wrapper)

    await wrapper.find('[data-test="sheet-clear"]').trigger('click')
    await wrapper.find('[data-test="sheet-apply"]').trigger('click')
    await flushPromises()

    expect(store.actorUserId).toBeNull()
    expect(store.action).toBeNull()
    expect(store.to).toBeNull()
    expect(store.entityTypes).toEqual(['Tasks'])
  })
})
