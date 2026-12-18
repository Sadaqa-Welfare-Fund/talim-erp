// @vitest-environment nuxt
import { afterEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

// See UserMenu.test.ts: unmocked, the global auth middleware never settles here.
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const getMock = vi.hoisted(() => vi.fn(async () => ({ currency: [{ id: 'c1', name: 'US Dollar', code: 'USD' }] })))
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import type { CreatePartnerBankAccount } from '~~/layers/partners/types/partner'
import PartnerBankAccountDialog from '~~/layers/partners/components/form/PartnerBankAccountDialog.vue'

/**
 * The dialog through the real modal, not a stub: what is pinned here is how it
 * opens and what closes it — the modal's own behaviour as this form uses it.
 * Its panel is portalled, so it is looked up in `document.body`.
 */
async function mountOpen(account: CreatePartnerBankAccount | null = null) {
  const pinia = createPinia()
  setActivePinia(pinia)
  const wrapper = await mountSuspended(PartnerBankAccountDialog, {
    props: { visible: false, account },
    global: { plugins: [pinia] },
    attachTo: document.body,
  })
  await wrapper.setProps({ visible: true })
  await flushPromises()
  // reka binds its outside-pointer listener a tick after opening.
  await new Promise((r) => setTimeout(r, 0))
  return wrapper
}

const dialog = () => document.body.querySelector<HTMLElement>('[role="dialog"]')
const escape = (target: EventTarget) =>
  target.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', code: 'Escape', bubbles: true }))
const closes = (w: Awaited<ReturnType<typeof mountOpen>>) =>
  (w.emitted('update:visible') ?? []).filter(([v]) => v === false).length

afterEach(() => { document.body.innerHTML = '' })

describe('PartnerBankAccountDialog', () => {
  it('opens outside the page, titled', async () => {
    const wrapper = await mountOpen()

    // Portalled to the body, so no sidebar or card can clip or out-stack it.
    expect(dialog()).not.toBeNull()
    expect(wrapper.element.contains(dialog()!)).toBe(false)
    expect(dialog()!.textContent).toContain('Bank account')
  })

  it('closes on Escape', async () => {
    const wrapper = await mountOpen()

    escape(document.activeElement ?? document.body)
    await flushPromises()

    expect(closes(wrapper)).toBe(1)
  })

  it('stays open on a click outside it, so a stray click keeps the draft', async () => {
    const wrapper = await mountOpen()

    document.body.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, button: 0 }))
    await flushPromises()

    expect(closes(wrapper)).toBe(0)
    expect(dialog()).not.toBeNull()
  })

  it('closes from its Cancel button', async () => {
    const wrapper = await mountOpen()

    ;[...dialog()!.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Cancel')!.click()
    await flushPromises()

    expect(closes(wrapper)).toBe(1)
  })

  it('closes only the currency dropdown on Escape, not the dialog', async () => {
    const wrapper = await mountOpen()
    const trigger = [...dialog()!.querySelectorAll<HTMLElement>('button')].find((b) => b.textContent?.includes('Select currency'))!
    trigger.dispatchEvent(new PointerEvent('pointerdown', { bubbles: true, button: 0, pointerType: 'mouse' }))
    trigger.click()
    await flushPromises()
    const listbox = () => document.body.querySelector('[role="listbox"]')
    expect(listbox()).not.toBeNull()

    escape(document.activeElement ?? document.body)
    await flushPromises()

    expect(listbox()).toBeNull()
    expect(closes(wrapper)).toBe(0)
    expect(dialog()).not.toBeNull()
  })

  it('saves the Official account flag its label ticks', async () => {
    const wrapper = await mountOpen({
      accountNo: '123', accountName: 'Ops', bankName: 'Ziraat', branch: null, address: null,
      swiftCode: null, iban: null, currency: 'c1', isOfficial: false,
    })

    ;[...dialog()!.querySelectorAll('label')].find((l) => l.textContent?.trim() === 'Official account')!.click()
    await flushPromises()
    ;[...dialog()!.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Save Account')!.click()
    await flushPromises()

    expect(wrapper.emitted('save')?.[0]?.[0]).toMatchObject({ isOfficial: true })
  })
})
