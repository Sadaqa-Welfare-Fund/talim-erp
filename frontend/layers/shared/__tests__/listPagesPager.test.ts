// @vitest-environment nuxt
/**
 * /notes and /interactions are lists, not tables, but offer page sizes like
 * the table pages do: both render AppPager under their feed. Pinned here: the
 * `pageNumber`/`pageSize` the next request carries after a page click and
 * after a size change.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

// See UserMenu.test.ts: the identity layer's route middleware hangs on the real useAuth().
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true, id: { value: 'u1' } }))

import NotesPage from '~~/layers/notes/pages/notes/index.vue'
import InteractionsPage from '~~/layers/interactions/pages/interactions/index.vue'

const CASES = [
  { name: 'notes', page: NotesPage, url: '/api/notes', sizes: ['5', '10', '20', '50'], initialSize: 5 },
  { name: 'interactions', page: InteractionsPage, url: '/api/interactions', sizes: ['10', '20', '50'], initialSize: 20 },
] as const

let listCalls: Record<string, unknown>[] = []

function installApi(url: string) {
  getMock.mockImplementation((u: string, params?: Record<string, unknown>) => {
    if (u !== url) return Promise.reject(new Error('not under test'))
    listCalls.push({ ...params })
    const pageSize = Number(params?.pageSize)
    const total = 120
    return Promise.resolve({
      items: Array.from({ length: pageSize }, (_, i) => ({ id: `r${i}`, author: { id: 'someone-else', name: 'A' } })),
      page: Number(params?.pageNumber), pageSize, totalCount: total,
      totalPages: Math.ceil(total / pageSize),
    })
  })
}

beforeEach(() => {
  getMock.mockReset()
  listCalls = []
})

describe.each(CASES)('$name list pager', (c) => {
  async function mountList() {
    setActivePinia(createPinia())
    installApi(c.url)
    // The entries themselves are not under test; the pager is.
    const wrapper = await mountSuspended(c.page, {
      global: { stubs: { NoteEntry: true, InteractionFeed: true } },
    })
    await flushPromises()
    return wrapper
  }

  it('requests the clicked page at the current size', async () => {
    const wrapper = await mountList()
    expect(listCalls.at(-1)).toMatchObject({ pageNumber: 1, pageSize: c.initialSize })
    await wrapper.find('[data-test="app-data-table-pager"] button[aria-label="Page 2"]').trigger('click')
    await flushPromises()
    expect(listCalls.at(-1)).toMatchObject({ pageNumber: 2, pageSize: c.initialSize })
  })

  it('offers its page sizes and restarts at page 1 on a size change', async () => {
    const wrapper = await mountList()
    const select = wrapper.find('[data-test="app-data-table-rows"]')
    expect(select.findAll('option').map(o => o.text())).toEqual(c.sizes)
    await select.setValue('50')
    await flushPromises()
    expect(listCalls.at(-1)).toMatchObject({ pageNumber: 1, pageSize: 50 })
  })
})
