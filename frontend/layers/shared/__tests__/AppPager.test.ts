// @vitest-environment nuxt
import { describe, expect, it } from 'vitest'
import { mountSuspended, mockNuxtImport } from '@nuxt/test-utils/runtime'
import AppPager from '~~/layers/shared/components/AppPager.vue'

// Unmocked, the global auth middleware's `useAuth()` never settles in this
// sandbox and hangs the mount (see UserMenu.test.ts).
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))

describe('AppPager', () => {
  it('emits a zero-based page with the current page size', async () => {
    const w = await mountSuspended(AppPager, { props: { page: 1, rows: 10, totalRecords: 30 } })
    await w.find('button[aria-label="Page 3"]').trigger('click')
    expect(w.emitted('page')?.[0]).toEqual([{ page: 2, rows: 10 }])
  })

  it('offers the page sizes and restarts at page 0 on a size change', async () => {
    const w = await mountSuspended(AppPager, {
      props: { page: 2, rows: 10, totalRecords: 30, rowsPerPageOptions: [10, 20, 50] },
    })
    const select = w.find('[data-test="app-data-table-rows"]')
    expect(select.findAll('option').map(o => o.text())).toEqual(['10', '20', '50'])
    await select.setValue('20')
    expect(w.emitted('page')?.[0]).toEqual([{ page: 0, rows: 20 }])
  })

  it('has no size selector without options', async () => {
    const w = await mountSuspended(AppPager, { props: { page: 1, rows: 10, totalRecords: 30 } })
    expect(w.find('[data-test="app-data-table-rows"]').exists()).toBe(false)
  })
})
