// @vitest-environment nuxt
/**
 * ContactForm's additional emails and phones: free-text tags bound to string
 * arrays. Pinned: Enter and comma add a tag, its delete button removes it, the
 * values reach validation (an invalid one is named), and the invalid field
 * carries `.app-invalid`, which scroll-to-first-error looks for.
 */
import { describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

// See UserMenu.test.ts: the identity layer's route middleware hangs on the real useAuth().
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({ get: vi.fn().mockResolvedValue([]), post: vi.fn() }))

import ContactForm from '~~/layers/contacts/components/ContactForm.vue'

const EMAILS = 'input[placeholder="mariana.work@example.org"]'

async function mountForm() {
  setActivePinia(createPinia())
  // happy-dom lacks scrollIntoView, which a blocked submit calls.
  Element.prototype.scrollIntoView = vi.fn()
  const w = await mountSuspended(ContactForm)
  await flushPromises()
  return w
}

const emailField = (w: Awaited<ReturnType<typeof mountForm>>) => w.find(EMAILS).element.closest('[data-slot="root"]')!
const tags = (w: Awaited<ReturnType<typeof mountForm>>) =>
  [...emailField(w).querySelectorAll('[data-slot="itemText"]')].map((t) => t.textContent?.trim())

describe('ContactForm additional emails', () => {
  it('adds a tag on Enter and on comma, and removes it from its delete button', async () => {
    const w = await mountForm()
    const input = w.find(EMAILS)

    await input.setValue('a@example.org')
    await input.trigger('keydown', { key: 'Enter' })
    // A typed comma arrives as an InputEvent whose `data` is the comma.
    ;(input.element as HTMLInputElement).value = 'b@example.org,'
    input.element.dispatchEvent(new InputEvent('input', { data: ',', bubbles: true }))
    await flushPromises()
    expect(tags(w)).toEqual(['a@example.org', 'b@example.org'])

    ;(emailField(w).querySelector('[data-slot="itemDelete"]') as HTMLElement).click()
    await flushPromises()
    expect(tags(w)).toEqual(['b@example.org'])
  })

  it('validates the tags and marks the field invalid', async () => {
    const w = await mountForm()
    const input = w.find(EMAILS)

    await input.setValue('not-an-email')
    await input.trigger('keydown', { key: 'Enter' })
    await w.find('form').trigger('submit')
    await flushPromises()

    expect(w.text()).toContain('Invalid email: not-an-email')
    expect(emailField(w).classList.contains('app-invalid')).toBe(true)
  })
})
