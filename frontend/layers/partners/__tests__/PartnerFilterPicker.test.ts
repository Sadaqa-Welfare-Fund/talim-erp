// @vitest-environment nuxt
import { describe, expect, it } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { defineComponent, h } from 'vue'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

import PartnerFilterPicker from '~~/layers/partners/components/PartnerFilterPicker.vue'

/** The modal, its slots drawn in place while open. */
const ModalStub = defineComponent({
  name: 'UModal',
  props: { open: Boolean, title: String, fullscreen: Boolean },
  emits: ['update:open'],
  setup: (p, { slots }) => () => p.open
    ? h('section', { 'data-test': 'picker', 'data-fullscreen': String(p.fullscreen) }, [h('h2', p.title), slots.body?.(), slots.footer?.()])
    : null,
})

const items = [
  { id: 'jo', name: 'Jordan' },
  { id: 'lb', name: 'Lebanon' },
  { id: 'ke', name: 'Kenya' },
]

async function mountPicker(props: Record<string, unknown>) {
  return mountSuspended(PartnerFilterPicker, {
    props: { open: true, title: 'Country', items, ...props },
    global: { stubs: { UModal: ModalStub } },
  })
}
type Wrapper = Awaited<ReturnType<typeof mountPicker>>

const option = (w: Wrapper, name: string) =>
  w.findAll('[data-test="picker-option"]').find((o) => o.text().includes(name))!

describe('PartnerFilterPicker', () => {
  it('opens full screen under the field name', async () => {
    const w = await mountPicker({ modelValue: null })
    const picker = w.find('[data-test="picker"]')
    expect(picker.attributes('data-fullscreen')).toBe('true')
    expect(picker.find('h2').text()).toBe('Country')
  })

  it('marks the picked values', async () => {
    const w = await mountPicker({ modelValue: ['lb'], multiple: true })
    expect(option(w, 'Lebanon').attributes('aria-checked')).toBe('true')
    expect(option(w, 'Jordan').attributes('aria-checked')).toBe('false')
  })

  describe('multiple', () => {
    it('adds a value and stays open for the next', async () => {
      const w = await mountPicker({ modelValue: ['lb'], multiple: true })
      await option(w, 'Jordan').trigger('click')
      expect(w.emitted('update:modelValue')!.at(-1)).toEqual([['lb', 'jo']])
      expect(w.emitted('update:open')).toBeUndefined()
    })

    it('removes a value already picked', async () => {
      const w = await mountPicker({ modelValue: ['lb', 'jo'], multiple: true })
      await option(w, 'Lebanon').trigger('click')
      expect(w.emitted('update:modelValue')!.at(-1)).toEqual([['jo']])
    })

    it('closes on Done', async () => {
      const w = await mountPicker({ modelValue: [], multiple: true })
      await w.find('[data-test="picker-done"]').trigger('click')
      expect(w.emitted('update:open')!.at(-1)).toEqual([false])
    })
  })

  describe('single', () => {
    it('picks the value and closes', async () => {
      const w = await mountPicker({ modelValue: null })
      await option(w, 'Kenya').trigger('click')
      expect(w.emitted('update:modelValue')!.at(-1)).toEqual(['ke'])
      expect(w.emitted('update:open')!.at(-1)).toEqual([false])
    })

    it('clears the value when it is tapped again', async () => {
      const w = await mountPicker({ modelValue: 'ke' })
      await option(w, 'Kenya').trigger('click')
      expect(w.emitted('update:modelValue')!.at(-1)).toEqual([null])
    })
  })

  it('narrows the options by the search, ignoring case', async () => {
    const w = await mountPicker({ modelValue: [], multiple: true, searchable: true })
    await w.find('[data-test="picker-search"]').setValue('LEB')
    const names = w.findAll('[data-test="picker-option"]').map((o) => o.text())
    expect(names).toEqual(['Lebanon'])
  })

  it('has no search unless asked', async () => {
    const w = await mountPicker({ modelValue: null })
    expect(w.find('[data-test="picker-search"]').exists()).toBe(false)
  })
})
