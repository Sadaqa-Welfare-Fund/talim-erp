import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { defineComponent, h, nextTick, ref } from 'vue'

/**
 * The field around `useInlineCatalogueCreate`: what it hands `UInputMenu`, and what it does with the id the
 * composable returns. The composable is replaced — its own contract is `useInlineCatalogueCreate.test.ts` — so each
 * test controls when and how a create settles.
 *
 * `UInputMenu` is stubbed: the stub records the props the field passes and lets a test fire `create` the way the
 * real menu does (with the raw search term). Which item Enter activates is decided inside Nuxt UI / reka-ui from
 * the `create-item` position, so that is asserted as configuration (`position: 'bottom'`), not by driving a
 * keyboard through the real menu.
 */
const createMock = vi.hoisted(() => vi.fn())
const offersMock = vi.hoisted(() => vi.fn())
const state = vi.hoisted(() => ({ creating: null as unknown as { value: boolean }, error: null as unknown as { value: string } }))

vi.mock('~~/layers/catalogues/composables/useInlineCatalogueCreate', () => ({
  useInlineCatalogueCreate: () => ({
    canCreate: { value: true },
    creating: state.creating,
    error: state.error,
    offersCreate: offersMock,
    create: createMock,
  }),
}))

import CatalogueSelect from '~~/layers/catalogues/components/CatalogueSelect.vue'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'

let menuProps: Record<string, unknown> = {}
let emitFromMenu: (event: string, ...args: unknown[]) => void = () => {}

const InputMenuStub = defineComponent({
  name: 'UInputMenu',
  inheritAttrs: false,
  props: ['modelValue', 'searchTerm', 'items', 'createItem', 'loading', 'multiple', 'id', 'color', 'highlight', 'placeholder', 'disabled', 'clear', 'labelKey', 'valueKey', 'ariaDescribedby'],
  emits: ['update:modelValue', 'update:searchTerm', 'create'],
  setup(props, { emit, slots, attrs }) {
    return () => {
      menuProps = { ...props, ...attrs }
      emitFromMenu = emit as never
      return h('div', { class: 'menu' }, slots['create-item-label']?.({ item: props.searchTerm }))
    }
  },
})

function deferred<T>() {
  let resolve!: (v: T) => void
  const promise = new Promise<T>((r) => { resolve = r })
  return { promise, resolve }
}

function mountField(props: Record<string, unknown> = {}) {
  return mount(CatalogueSelect, {
    props: { catalogue: 'tag', noun: 'tag', ...props },
    global: { stubs: { UInputMenu: InputMenuStub } },
  })
}

async function typeIn(term: string) {
  emitFromMenu('update:searchTerm', term)
  await nextTick()
}

beforeEach(() => {
  setActivePinia(createPinia())
  useCataloguesStore().map.tag = [{ id: 't1', name: 'Education', code: null }]
  state.creating = ref(false)
  state.error = ref('')
  createMock.mockReset()
  offersMock.mockReset().mockReturnValue(true)
})

describe('CatalogueSelect — the create item', () => {
  it('is offered at the bottom, so Enter keeps selecting an existing match', async () => {
    mountField()
    await typeIn('Edu')
    expect(menuProps.createItem).toEqual({ when: 'always', position: 'bottom' })
  })

  it('is withheld when the composable does not offer it', async () => {
    offersMock.mockReturnValue(false)
    mountField()
    await typeIn('Education')
    expect(menuProps.createItem).toBe(false)
  })

  it('is labelled with the canonical name that will be sent', async () => {
    const wrapper = mountField()
    await typeIn('  Water   and sanitation ')
    expect(wrapper.text()).toContain('Create "Water and sanitation"')
  })

  it('shows the busy state while a create runs', async () => {
    mountField()
    state.creating.value = true
    await nextTick()
    expect(menuProps.loading).toBe(true)
  })
})

describe('CatalogueSelect — the returned id', () => {
  it('replaces the value of a single field', async () => {
    createMock.mockResolvedValue('t9')
    const wrapper = mountField({ modelValue: 't1' })
    await typeIn('Health')

    emitFromMenu('create', 'Health')
    await flush()

    expect(wrapper.emitted('update:modelValue')!.at(-1)).toEqual(['t9'])
  })

  it('appends to a multiple field', async () => {
    createMock.mockResolvedValue('t9')
    const wrapper = mountField({ multiple: true, modelValue: ['t1'] })

    emitFromMenu('create', 'Health')
    await flush()

    expect(wrapper.emitted('update:modelValue')!.at(-1)).toEqual([['t1', 't9']])
  })

  it('does not append an id the multiple field already holds', async () => {
    createMock.mockResolvedValue('t1')
    const wrapper = mountField({ multiple: true, modelValue: ['t1'] })

    emitFromMenu('create', 'education')
    await flush()

    expect(wrapper.emitted('update:modelValue')).toBeUndefined()
  })

  it('clears the search after a create', async () => {
    createMock.mockResolvedValue('t9')
    mountField()
    await typeIn('Health')

    emitFromMenu('create', 'Health')
    await flush()

    expect(menuProps.searchTerm).toBe('')
  })

  it('keeps the search when nothing came back, so the user can correct it', async () => {
    createMock.mockResolvedValue(null)
    const wrapper = mountField()
    await typeIn('Health')

    emitFromMenu('create', 'Health')
    await flush()

    expect(menuProps.searchTerm).toBe('Health')
    expect(wrapper.emitted('update:modelValue')).toBeUndefined()
  })

  // Vue drops `emit` from an unmounted instance; this pins that a late create cannot reach a closed form.
  it('writes nothing when it is unmounted before the create settles', async () => {
    const pending = deferred<string | null>()
    createMock.mockReturnValue(pending.promise)
    const wrapper = mountField()

    emitFromMenu('create', 'Health')
    wrapper.unmount()
    pending.resolve('t9')
    await flush()

    expect(wrapper.emitted('update:modelValue')).toBeUndefined()
  })
})

describe('CatalogueSelect — the error', () => {
  it('is announced and tied to the control', async () => {
    const wrapper = mountField({ id: 'tags' })
    state.error.value = 'Could not create the tag "Health".'
    await nextTick()

    const alert = wrapper.get('[role="alert"]')
    expect(alert.text()).toContain('Health')
    expect(menuProps['aria-describedby'] ?? menuProps.ariaDescribedby).toBe(alert.attributes('id'))
  })

  it('does not mark the field invalid — that is the form\'s submit validation', async () => {
    mountField()
    state.error.value = 'Could not create the tag "Health".'
    await nextTick()

    expect(menuProps.color).toBeUndefined()
    expect(menuProps.highlight).toBeFalsy()
  })

  it('still gives the error an id when the caller passes none', async () => {
    const wrapper = mountField()
    state.error.value = 'x'
    await nextTick()
    expect(wrapper.get('[role="alert"]').attributes('id')).toBeTruthy()
  })
})

describe('CatalogueSelect — the clear button', () => {
  it('is off unless the caller asks for it', () => {
    mountField()
    expect(menuProps.clear).toBe(false)
  })

  it('is passed to the menu when the caller asks for it', () => {
    mountField({ clear: true })
    expect(menuProps.clear).toBe(true)
  })
})

describe('CatalogueSelect — options', () => {
  it('lists the directory plus a held value it no longer carries', () => {
    mountField({ initial: [{ id: 'gone', name: 'Old tag' }], multiple: true })
    expect((menuProps.items as { name: string }[]).map((i) => i.name)).toEqual(['Education', 'Old tag (retired)'])
  })
})

async function flush() {
  await new Promise((r) => setTimeout(r, 0))
  await nextTick()
}
