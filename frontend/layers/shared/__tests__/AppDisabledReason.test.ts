// @vitest-environment nuxt
import { afterEach, describe, expect, it } from 'vitest'
import { defineComponent, h } from 'vue'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { UApp, UButton } from '#components'
import AppDisabledReason from '~~/layers/shared/components/AppDisabledReason.vue'

// See UserMenu.test.ts: unmocked, the global auth middleware never settles here.
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

afterEach(() => { document.body.innerHTML = '' })

const REASON = 'Partner is archived'
/** The real UTooltip (not the global stub), under UApp's tooltip provider as in app.vue. */
const mountWith = (reason: string | null) =>
  mountSuspended(defineComponent({
    setup: () => () => h(UApp, { tooltip: { delayDuration: 0 } }, () =>
      h(AppDisabledReason, { reason }, () => h(UButton, { label: 'Create Task', disabled: !!reason }))),
  }), { attachTo: document.body, global: { stubs: { UTooltip: false } } })

const tooltipText = () =>
  [...document.body.querySelectorAll('[role="tooltip"], [data-slot="content"]')].map((e) => e.textContent).join(' ')

describe('AppDisabledReason', () => {
  // A disabled <button> gets no pointer or focus events, so a tooltip on the
  // button itself never shows — the wrapper is the trigger instead.
  it('with a reason, the wrapper is focusable and focusing it shows the reason', async () => {
    const w = await mountWith(REASON)
    const trigger = w.find('[data-test="disabled-reason-trigger"]')
    expect(trigger.attributes('tabindex')).toBe('0')
    ;(trigger.element as HTMLElement).focus()
    await flushPromises()
    await new Promise((r) => setTimeout(r, 0))
    expect(tooltipText()).toContain(REASON)
    w.unmount()
  })

  it('hovering the wrapper shows the reason', async () => {
    const w = await mountWith(REASON)
    const el = w.find('[data-test="disabled-reason-trigger"]').element
    el.dispatchEvent(new PointerEvent('pointermove', { bubbles: true, pointerType: 'mouse' }))
    await new Promise((r) => setTimeout(r, 50))
    await flushPromises()
    expect(tooltipText()).toContain(REASON)
    w.unmount()
  })

  it('exposes the reason to screen readers through aria-describedby', async () => {
    const w = await mountWith(REASON)
    const id = w.find('[data-test="disabled-reason-trigger"]').attributes('aria-describedby')
    expect(id).toBeTruthy()
    expect(document.getElementById(id!)?.textContent).toBe(REASON)
    w.unmount()
  })

  it('without a reason, the wrapper is not a tab stop of its own', async () => {
    const w = await mountWith(null)
    expect(w.find('[data-test="disabled-reason-trigger"]').attributes('tabindex')).toBeUndefined()
    expect(w.find('button').attributes('disabled')).toBeUndefined()
    w.unmount()
  })
})
