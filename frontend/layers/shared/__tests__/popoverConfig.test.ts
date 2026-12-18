// @vitest-environment nuxt
import { describe, expect, it } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'

// The identity layer's `auth.global` middleware calls the real `useAuth()`,
// which never settles in the nuxt environment (see UserMenu.test.ts).
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))

// A tall popover (the partners Filters panel) opened low in the viewport used to
// hang below the fold with its last button unreachable.
describe('ui.popover theme', () => {
  it('caps content to the available height and scrolls', () => {
    const content = String(useAppConfig().ui.popover.slots.content)
    expect(content).toContain('max-h-(--reka-popover-content-available-height)')
    expect(content).toContain('overflow-y-auto')
  })
})
