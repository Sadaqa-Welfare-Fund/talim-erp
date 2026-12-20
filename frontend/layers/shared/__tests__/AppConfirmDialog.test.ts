// @vitest-environment nuxt
import { afterEach, describe, expect, it } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import AppConfirmDialog from '~~/layers/shared/components/AppConfirmDialog.vue'
import { confirmStore, dismissConfirm, requireConfirm } from '~~/layers/shared/composables/useAppConfirm'

// See UserMenu.test.ts: unmocked, the global auth middleware never settles here.
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

/** The host through the real UModal, opened the way `useAppConfirm().require()` does. */
async function mountOpen() {
  const w = await mountSuspended(AppConfirmDialog, { attachTo: document.body })
  requireConfirm({ header: 'Delete partner', message: 'This cannot be undone.' })
  await flushPromises()
  // reka binds its outside-pointer listener a tick after opening.
  await new Promise((r) => setTimeout(r, 0))
  return w
}

const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')

afterEach(async () => {
  if (confirmStore.open) dismissConfirm()
  await flushPromises()
  document.body.innerHTML = ''
})

describe('AppConfirmDialog', () => {
  // PrimeVue's ConfirmDialog ignored backdrop clicks; a stray click must not
  // count as an answer (dismissal still fires onHide, e.g. PartnerForm's leave guard).
  it('stays open on a click outside it', async () => {
    const w = await mountOpen()
    document.body.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, button: 0 }))
    await flushPromises()
    expect(confirmStore.open).toBe(true)
    expect(dialog()).not.toBeNull()
    w.unmount()
  })

  it('describes the dialog with its message, for screen readers', async () => {
    const w = await mountOpen()
    const id = dialog()!.getAttribute('aria-describedby')
    expect(id).toBeTruthy()
    expect(document.getElementById(id!)?.textContent).toContain('This cannot be undone.')
    w.unmount()
  })
})
