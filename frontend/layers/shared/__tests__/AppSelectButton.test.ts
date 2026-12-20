// @vitest-environment nuxt
import { describe, expect, it } from 'vitest'
import { mountSuspended, mockNuxtImport } from '@nuxt/test-utils/runtime'
import AppSelectButton from '~~/layers/shared/components/AppSelectButton.vue'

// The identity layer's `auth.global` route middleware runs on every mounted
// route and, unmocked, calls the real `useAuth()`, which never settles in the
// nuxt environment (see UserMenu.test.ts). AppSelectButton has nothing to do
// with auth; this only lets it mount.
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))

const options = [{ label: 'All', value: 'all' }, { label: 'Mine', value: 'mine' }]

describe('AppSelectButton', () => {
  it('renders one pressed-state button per option', async () => {
    const w = await mountSuspended(AppSelectButton, {
      props: { modelValue: 'mine', options, optionLabel: 'label', optionValue: 'value' },
    })
    const buttons = w.findAll('button')
    expect(buttons.map((b) => b.text())).toEqual(['All', 'Mine'])
    expect(buttons[1]!.attributes('aria-pressed')).toBe('true')
    expect(buttons[0]!.attributes('aria-pressed')).toBe('false')
  })

  it('prints the pressed option as Ledger\'s ink-filled chip, and only that one', async () => {
    const w = await mountSuspended(AppSelectButton, {
      props: { modelValue: 'mine', options, optionLabel: 'label', optionValue: 'value' },
    })
    const [all, mine] = w.findAll('button')
    expect(mine!.classes()).toEqual(expect.arrayContaining(['ledger-chip', 'ledger-chip-on']))
    expect(all!.classes()).toContain('ledger-chip')
    expect(all!.classes()).not.toContain('ledger-chip-on')
    // Square, and free of the sed debris that once corrupted the pressed classes.
    expect(w.html()).not.toMatch(/rounded|rgba|\(0,0,0/)
  })

  it('emits the option value on click', async () => {
    const w = await mountSuspended(AppSelectButton, {
      props: { modelValue: 'mine', options, optionLabel: 'label', optionValue: 'value' },
    })
    await w.findAll('button')[0]!.trigger('click')
    expect(w.emitted('update:modelValue')?.[0]).toEqual(['all'])
  })

  it('does not clear the selection when allowEmpty is false', async () => {
    const w = await mountSuspended(AppSelectButton, {
      props: { modelValue: 'mine', options, optionLabel: 'label', optionValue: 'value', allowEmpty: false },
    })
    await w.findAll('button')[1]!.trigger('click')
    expect(w.emitted('update:modelValue')).toBeUndefined()
  })

  it('clears the selection on re-click when allowEmpty is true', async () => {
    const w = await mountSuspended(AppSelectButton, {
      props: { modelValue: 'mine', options, optionLabel: 'label', optionValue: 'value' },
    })
    await w.findAll('button')[1]!.trigger('click')
    expect(w.emitted('update:modelValue')?.[0]).toEqual([null])
  })

  it('treats plain string options as both label and value', async () => {
    const w = await mountSuspended(AppSelectButton, { props: { modelValue: 'b', options: ['a', 'b'] } })
    expect(w.findAll('button').map((b) => b.text())).toEqual(['a', 'b'])
  })

  it('names the group for assistive tech', async () => {
    const w = await mountSuspended(AppSelectButton, {
      props: { modelValue: 'b', options: ['a', 'b'], ariaLabel: 'Score' },
    })
    const group = w.find('[role="group"]')
    expect(group.exists()).toBe(true)
    expect(group.attributes('aria-label')).toBe('Score')
  })
})
