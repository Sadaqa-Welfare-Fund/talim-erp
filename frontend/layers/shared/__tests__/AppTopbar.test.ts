/**
 * `useRoute` and `useColorMode` are Nuxt auto-imports (the latter from the
 * `@nuxtjs/color-mode` module), so in this Vitest environment
 * (`@nuxt/test-utils/config`) the auto-import transform rewrites the bare
 * call into a real import — `vi.stubGlobal` never gets a look-in. `mockNuxtImport`
 * is what actually intercepts them, the same pattern `rolePermissionEditor.test.ts`
 * already uses for `useRoute`. `NotificationBell` pulls in `useMyAccess`, a
 * Pinia notifications store and polling — well outside what this test cares
 * about — so it goes in `global.stubs` (matched by inferred SFC name), never
 * `global.components`, which only extends the runtime resolution registry that
 * a statically-imported child never consults.
 *
 * `AppTopbar` itself now also calls `useMyAccess()` directly (for the
 * `meta.greeting` heading), so it's mocked here too — `displayName` as a
 * `{ value }` box, the same shape `MeRecentActivity.test.ts` already uses for
 * this composable's mocked fields (e.g. `id: { value: 'u1' }`).
 */
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mount } from '@vue/test-utils'
import { defineComponent, h } from 'vue'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'

const routeMeta = vi.hoisted(() => ({ meta: {} as Record<string, unknown> }))
const identity = vi.hoisted(() => ({ displayName: 'Ana' }))

mockNuxtImport('useRoute', () => () => ({ meta: routeMeta.meta }))
mockNuxtImport('useColorMode', () => () => ({ value: 'light', preference: 'light' }))

vi.mock('~~/layers/identity/composables/useMyAccess', () => ({
  useMyAccess: () => ({ displayName: { value: identity.displayName } }),
}))

const NotificationBell = defineComponent({ name: 'NotificationBell', setup: () => () => h('div', { class: 'NotificationBell' }) })
// The search trigger owns a store, a global shortcut and the palette; it has its own test (layers/search).
const SearchButton = defineComponent({ name: 'SearchButton', setup: () => () => h('div', { class: 'SearchButton' }) })
// The icon controls are Nuxt UI buttons; a plain <button> keeps this test on the heading.
const UButton = defineComponent({ name: 'UButton', inheritAttrs: true, setup: () => () => h('button', { type: 'button' }) })
const ClientOnly = defineComponent({ name: 'ClientOnly', setup: (_, { slots }) => () => slots.default?.() })

import AppTopbar from '~~/layers/shared/components/AppTopbar.vue'

function mountTopbar() {
  return mount(AppTopbar, {
    global: { stubs: { NotificationBell, SearchButton, ClientOnly, UButton } },
  })
}

describe('AppTopbar', () => {
  beforeEach(() => {
    identity.displayName = 'Ana'
  })

  it('renders no heading when the route sets no title', () => {
    routeMeta.meta = {}
    const w = mountTopbar()
    expect(w.find('h1').exists()).toBe(false)
  })

  it('renders the route title when set', () => {
    routeMeta.meta = { title: 'Tasks' }
    const w = mountTopbar()
    expect(w.find('h1').exists()).toBe(true)
    expect(w.find('h1').text()).toBe('Tasks')
  })

  it('greets the caller by name when the route opts in via meta.greeting', () => {
    routeMeta.meta = { greeting: true }
    const w = mountTopbar()
    expect(w.find('h1').exists()).toBe(true)
    expect(w.find('h1').text()).toBe('Hello, Ana')
  })

  it('falls back to a bare "Hello" when the caller has no display name', () => {
    identity.displayName = ''
    routeMeta.meta = { greeting: true }
    const w = mountTopbar()
    expect(w.find('h1').text()).toBe('Hello')
  })

  it('holds a dock for the page\'s main action, for a phone', () => {
    routeMeta.meta = { title: 'Partners' }
    const w = mountTopbar()
    expect(w.find('header #app-topbar-actions').exists()).toBe(true)
  })

  it('renders the search trigger ahead of the theme toggle and the bell', () => {
    routeMeta.meta = { title: 'Partners' }
    const w = mountTopbar()
    const html = w.html()
    expect(w.find('.SearchButton').exists()).toBe(true)
    expect(html.indexOf('SearchButton')).toBeLessThan(html.indexOf('NotificationBell'))
  })
})
