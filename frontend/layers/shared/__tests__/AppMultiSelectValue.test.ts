// @vitest-environment nuxt
import { describe, expect, it } from 'vitest'
import { mountSuspended, mockNuxtImport } from '@nuxt/test-utils/runtime'
import AppMultiSelectValue from '~~/layers/shared/components/AppMultiSelectValue.vue'

// The global auth middleware never settles in the nuxt environment unmocked
// (see UserMenu.test.ts); nothing here is about auth.
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))

const items = [
  { id: 'ke', name: 'Kenya' },
  { id: 'ug', name: 'Uganda' },
  { id: 'tz', name: 'Tanzania' },
]
// Stands in for the select slot's `ui`: the classes are what mark which
// theme slot the span is styled as.
const ui = { value: () => 'is-value', placeholder: () => 'is-placeholder' }

function mountValue(modelValue: unknown) {
  return mountSuspended(AppMultiSelectValue, {
    props: { modelValue, items, maxLabels: 2, placeholder: 'Country', ui },
  })
}

describe('AppMultiSelectValue', () => {
  it('shows the placeholder, styled as one, when nothing is chosen', async () => {
    for (const empty of [[], undefined, null]) {
      const span = (await mountValue(empty)).find('span')
      expect(span.text()).toBe('Country')
      expect(span.classes()).toContain('is-placeholder')
      expect(span.attributes('data-slot')).toBe('placeholder')
    }
  })

  it('joins the chosen labels up to maxLabels, styled as the value', async () => {
    const span = (await mountValue(['ug', 'ke'])).find('span')
    expect(span.text()).toBe('Uganda, Kenya')
    expect(span.classes()).toContain('is-value')
    expect(span.attributes('data-slot')).toBe('value')
  })

  it('collapses to PrimeVue\'s count past maxLabels', async () => {
    expect((await mountValue(['ke', 'ug', 'tz'])).text()).toBe('3 items selected')
  })

  it('takes a custom count label and keys', async () => {
    const w = await mountSuspended(AppMultiSelectValue, {
      props: {
        modelValue: ['a', 'b', 'c'],
        items: [{ value: 'a', label: 'A' }],
        maxLabels: 2,
        placeholder: 'Any',
        ui,
        countLabel: '{0} modules',
        labelKey: 'label',
        valueKey: 'value',
      },
    })
    expect(w.text()).toBe('3 modules')
  })
})
