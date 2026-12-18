import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { mount } from '@vue/test-utils'
import { defineComponent, h, nextTick } from 'vue'

const perms = vi.hoisted(() => ({ value: [] as string[] }))
const shortcuts = vi.hoisted(() => ({ config: null as Record<string, unknown> | null }))

mockNuxtImport('useMyAccess', () => () => ({ hasPermission: (p: string) => perms.value.includes(p) }))
mockNuxtImport('defineShortcuts', () => (config: Record<string, unknown>) => {
  shortcuts.config = config
})

import SearchButton from '../components/SearchButton.vue'

const SearchPalette = defineComponent({
  name: 'SearchPalette',
  props: { open: { type: Boolean, default: false } },
  setup: props => () => h('div', { 'data-palette': String(props.open) }),
})
const UButton = defineComponent({
  name: 'UButton',
  setup: (_, { slots, attrs }) => () => h('button', { type: 'button', ...attrs }, slots.default?.()),
})
const UKbd = defineComponent({ name: 'UKbd', setup: (_, { slots }) => () => h('kbd', slots.default?.()) })

function mountButton() {
  return mount(SearchButton, { global: { stubs: { SearchPalette, UButton, UKbd } } })
}

/** The handler a `defineShortcuts` entry runs, whichever shape it was written in. */
function run(key: string) {
  const entry = shortcuts.config?.[key] as (() => void) | { handler: () => void } | undefined
  if (!entry) throw new Error(`no shortcut ${key}`)
  if (typeof entry === 'function') entry()
  else entry.handler()
}

beforeEach(() => {
  perms.value = ['srm.access', 'srm:partners.read']
  shortcuts.config = null
})

describe('SearchButton', () => {
  it('renders a labelled trigger that opens the palette', async () => {
    const w = mountButton()
    const button = w.find('button')
    expect(button.attributes('aria-label')).toBe('Search everything')
    expect(button.text()).toContain('Search')
    expect(w.find('[data-palette]').attributes('data-palette')).toBe('false')

    await button.trigger('click')
    expect(w.find('[data-palette]').attributes('data-palette')).toBe('true')
  })

  it('opens the palette on meta_k (Ctrl+K off macOS), even from inside a field', async () => {
    const w = mountButton()
    const entry = shortcuts.config?.meta_k as { usingInput?: boolean }
    expect(entry.usingInput).toBe(true)
    run('meta_k')
    await nextTick()
    expect(w.find('[data-palette]').attributes('data-palette')).toBe('true')
  })

  it('registers no ctrl_k: Nuxt UI maps meta to Ctrl off macOS, and Ctrl+K is kill-line on a Mac', () => {
    mountButton()
    expect(shortcuts.config).not.toHaveProperty('ctrl_k')
  })

  it('hides the key hints from the name and states the shortcut instead', () => {
    const w = mountButton()
    const button = w.find('button')
    expect(button.attributes('aria-keyshortcuts')).toBe('Meta+K')
    expect(button.find('kbd').element.closest('[aria-hidden="true"]')).not.toBeNull()
  })

  it('is absent, and its shortcut inert, for a reader of no searchable type', async () => {
    perms.value = ['srm.access', 'srm:catalogues.read']
    const w = mountButton()
    expect(w.find('button').exists()).toBe(false)
    run('meta_k')
    await nextTick()
    expect(w.find('[data-palette]').exists()).toBe(false)
  })

  it('is absent without SRM access', () => {
    perms.value = ['srm:partners.read']
    const w = mountButton()
    expect(w.find('button').exists()).toBe(false)
  })
})
