// @vitest-environment nuxt
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { defineComponent, h, ref } from 'vue'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
// Below `md` or not, as the bar's media query would answer.
const screen = vi.hoisted(() => ({ phone: true }))
mockNuxtImport('useMediaQuery', () => () => ref(screen.phone))

import AppActionBar from '~~/layers/shared/components/AppActionBar.vue'

/** The shell's dock, as AppShell renders it. */
function dock(id = 'app-action-bar') {
  const el = document.createElement('div')
  el.id = id
  document.body.appendChild(el)
  return el
}

const Host = defineComponent({
  setup: () => () => h('section', { 'data-test': 'page' }, [
    h(AppActionBar, null, {
      default: ({ docked }: { docked: boolean }) => h('button', { 'data-test': 'act', 'data-docked': String(docked) }, 'New Task'),
    }),
  ]),
})

/** A page docking its action into the topbar instead of the bottom bar. */
const TopbarHost = defineComponent({
  setup: () => () => h('section', { 'data-test': 'page' }, [
    h(AppActionBar, { dock: 'app-topbar-actions' }, {
      default: () => h('button', { 'data-test': 'act' }, '+'),
    }),
  ]),
})

const mounted: { unmount: () => void }[] = []
async function mountHost(host = Host) {
  const w = await mountSuspended(host, { attachTo: document.body })
  mounted.push(w)
  await flushPromises()
  return w
}

beforeEach(() => { screen.phone = true })
afterEach(() => {
  mounted.splice(0).forEach((w) => w.unmount())
  document.getElementById('app-action-bar')?.remove()
  document.getElementById('app-topbar-actions')?.remove()
})

describe('AppActionBar', () => {
  it('docks its actions in the shell\'s bar on a phone', async () => {
    const bar = dock()
    const w = await mountHost()

    expect(bar.querySelector('[data-test="act"]')?.getAttribute('data-docked')).toBe('true')
    expect(w.find('[data-test="page"] [data-test="act"]').exists()).toBe(false)
  })

  it('leaves its actions in the page on a wider screen', async () => {
    screen.phone = false
    const bar = dock()
    const w = await mountHost()

    expect(bar.children).toHaveLength(0)
    expect(w.find('[data-test="page"] [data-test="act"]').attributes('data-docked')).toBe('false')
  })

  it('leaves its actions in the page when no shell is there to dock them', async () => {
    const w = await mountHost()

    expect(w.find('[data-test="page"] [data-test="act"]').attributes('data-docked')).toBe('false')
  })

  it('empties the bar again when the page leaves', async () => {
    const bar = dock()
    const w = await mountHost()

    w.unmount()
    mounted.splice(0)

    expect(bar.children).toHaveLength(0)
  })

  it('docks into the dock it names, leaving the bottom bar empty', async () => {
    const bottom = dock()
    const top = dock('app-topbar-actions')
    await mountHost(TopbarHost)

    expect(top.querySelector('[data-test="act"]')).not.toBeNull()
    expect(bottom.children).toHaveLength(0)
  })
})
