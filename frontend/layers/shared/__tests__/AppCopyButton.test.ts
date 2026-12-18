// @vitest-environment nuxt
import { afterEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
const toast = vi.hoisted(() => ({ success: vi.fn(), error: vi.fn() }))
mockNuxtImport('useAppToast', () => () => toast)

import AppCopyButton from '~~/layers/shared/components/AppCopyButton.vue'

const writeText = vi.fn()
Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true })

afterEach(() => {
  writeText.mockReset()
  toast.success.mockReset()
  toast.error.mockReset()
})

describe('AppCopyButton', () => {
  it('names what it copies for a screen reader', async () => {
    const w = await mountSuspended(AppCopyButton, { props: { value: 'ops@crescent.org', label: 'email' } })

    expect(w.find('button').attributes('aria-label')).toBe('Copy email')
  })

  it('writes the value to the clipboard and confirms it', async () => {
    writeText.mockResolvedValue(undefined)
    const w = await mountSuspended(AppCopyButton, { props: { value: 'ops@crescent.org', label: 'email' } })

    await w.find('button').trigger('click')
    await flushPromises()

    expect(writeText).toHaveBeenCalledWith('ops@crescent.org')
    expect(toast.success).toHaveBeenCalledWith('Email copied', 'ops@crescent.org')
    expect(w.find('button').attributes('aria-label')).toBe('Email copied')
  })

  it('says so when the clipboard refuses', async () => {
    writeText.mockRejectedValue(new Error('denied'))
    const w = await mountSuspended(AppCopyButton, { props: { value: 'x', label: 'phone' } })

    await w.find('button').trigger('click')
    await flushPromises()

    expect(toast.error).toHaveBeenCalled()
    expect(toast.success).not.toHaveBeenCalled()
  })
})
