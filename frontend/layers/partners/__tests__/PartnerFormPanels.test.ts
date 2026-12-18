// @vitest-environment nuxt
/**
 * PartnerForm's four collapsible sections. Pinned: each opens by default,
 * its chevron collapses and re-opens it, and a collapsed section keeps its
 * fields MOUNTED — the per-section issue count walks the DOM for `.app-invalid`,
 * so a section that unmounted on collapse would read "no problems" while
 * blocking submit.
 */
import { describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

// See UserMenu.test.ts: the identity layer's route middleware hangs on the real useAuth().
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({ get: vi.fn().mockResolvedValue([]) }))

import PartnerForm from '~~/layers/partners/components/PartnerForm.vue'

async function mountForm() {
  setActivePinia(createPinia())
  const w = await mountSuspended(PartnerForm, { props: { mode: 'create' } })
  await flushPromises()
  return w
}

const section = (w: Awaited<ReturnType<typeof mountForm>>, name: string) =>
  w.find(`[data-form-section="${name}"]`)

describe('PartnerForm sections', () => {
  it('renders the four sections open', async () => {
    const w = await mountForm()
    for (const name of ['identity', 'location', 'compliance', 'banking']) {
      const toggle = section(w, name).find('button[aria-label="Collapse section"]')
      expect(toggle.exists()).toBe(true)
      expect(toggle.attributes('aria-expanded')).toBe('true')
    }
  })

  it('collapses and re-opens a section from its chevron, keeping its fields mounted', async () => {
    const w = await mountForm()
    const identity = section(w, 'identity')

    await identity.find('button[aria-label="Collapse section"]').trigger('click')
    const expand = identity.find('button[aria-label="Expand section"]')
    expect(expand.attributes('aria-expanded')).toBe('false')
    // Still in the DOM, only hidden — the issue count depends on it.
    expect(identity.find('input[placeholder="Al-Birr Foundation"]').exists()).toBe(true)
    expect(identity.find('input[placeholder="Al-Birr Foundation"]').isVisible()).toBe(false)

    await expand.trigger('click')
    expect(identity.find('input[placeholder="Al-Birr Foundation"]').isVisible()).toBe(true)
    // The other sections are independent.
    expect(section(w, 'location').find('button[aria-label="Collapse section"]').exists()).toBe(true)
  })
})
