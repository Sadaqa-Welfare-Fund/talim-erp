// @vitest-environment nuxt
import { afterEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

// See UserMenu.test.ts: unmocked, the global auth middleware never settles here.
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({ get: vi.fn(async () => ({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })) }))
mockNuxtImport('useAppToast', () => () => ({ success: vi.fn(), error: vi.fn() }))

const createMock = vi.hoisted(() => vi.fn())
vi.mock('~~/layers/projects/stores/useProjectStore', () => ({
  useProjectStore: () => ({ create: createMock, loading: false }),
}))
vi.mock('~~/layers/shared/composables/useCataloguesStore', () => ({
  useCataloguesStore: () => ({ ensureLoaded: vi.fn(), options: () => [], optionsWith: () => [] }),
}))

import ProjectCreateModal from '~~/layers/projects/components/ProjectCreateModal.vue'

/**
 * The number fields: what a typed value writes, what an emptied one does, and
 * that an invalid one is findable by `.app-invalid` (the modal scrolls to it).
 * The modal is portalled, so its fields are looked up in `document.body`.
 */
async function mountOpen() {
  setActivePinia(createPinia())
  Element.prototype.scrollIntoView = vi.fn()
  const wrapper = await mountSuspended(ProjectCreateModal, {
    props: { visible: true, partnerId: 'p1', partnerName: 'Acme' },
    attachTo: document.body,
  })
  await flushPromises()
  return wrapper
}

const yearInput = () => document.body.querySelector<HTMLInputElement>('input[placeholder="2027"]')!
const submit = async () => {
  ;[...document.body.querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Create Project')!.click()
  await flushPromises()
}
const text = () => document.body.textContent ?? ''

afterEach(() => {
  createMock.mockReset()
  document.body.innerHTML = ''
})

describe('ProjectCreateModal number fields', () => {
  it('marks an empty required number invalid with app-invalid', async () => {
    await mountOpen()
    await submit()

    expect(text()).toContain('Year is required')
    expect(yearInput().classList.contains('app-invalid')).toBe(true)
    expect(createMock).not.toHaveBeenCalled()
  })

  it('a typed year satisfies the rule, and emptying it brings the rule back', async () => {
    await mountOpen()
    const input = yearInput()

    input.value = '2027'
    input.dispatchEvent(new Event('input', { bubbles: true }))
    input.dispatchEvent(new Event('change', { bubbles: true }))
    input.dispatchEvent(new Event('blur', { bubbles: true }))
    await flushPromises()
    await submit()
    expect(text()).not.toContain('Year is required')
    expect(input.value).toBe('2027')

    input.value = ''
    input.dispatchEvent(new Event('input', { bubbles: true }))
    input.dispatchEvent(new Event('change', { bubbles: true }))
    input.dispatchEvent(new Event('blur', { bubbles: true }))
    await flushPromises()
    await submit()
    expect(text()).toContain('Year is required')
  })
})
