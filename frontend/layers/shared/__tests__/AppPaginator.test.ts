// @vitest-environment nuxt
import { describe, expect, it } from 'vitest'
import { mountSuspended, mockNuxtImport } from '@nuxt/test-utils/runtime'
import AppPaginator from '~~/layers/shared/components/AppPaginator.vue'

// Unmocked, the global auth middleware's `useAuth()` never settles in this
// sandbox and hangs the mount (see UserMenu.test.ts).
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))

describe('AppPaginator', () => {
  it('renders nothing when everything fits on one page', async () => {
    const w = await mountSuspended(AppPaginator, { props: { rows: 5, totalRecords: 5, pageNumber: 1 } })
    expect(w.find('nav').exists()).toBe(false)
  })

  it('emits a zero-based page and the page size', async () => {
    const w = await mountSuspended(AppPaginator, { props: { rows: 5, totalRecords: 12, pageNumber: 1 } })
    await w.find('button[aria-label="Page 2"]').trigger('click')
    expect(w.emitted('page')?.[0]).toEqual([{ page: 1, rows: 5 }])
  })
})
