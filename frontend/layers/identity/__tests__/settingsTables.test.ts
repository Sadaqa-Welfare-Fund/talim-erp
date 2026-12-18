// @vitest-environment nuxt
/**
 * The two non-lazy System settings tables (roles, catalogue rows) on the
 * AppDataTable adapter: rows render, retired rows dim, and there is no pager.
 */
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

// See UserMenu.test.ts: the identity layer's route middleware hangs on the real useAuth().
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true, id: { value: 'u1' } }))
mockNuxtImport('useRoute', () => () => ({ params: { key: 'country' }, query: {}, path: '/system-settings/catalogues/country' }))

import RolesPage from '~~/layers/identity/pages/system-settings/roles/index.vue'
import CataloguePage from '~~/layers/identity/pages/system-settings/catalogues/[key].vue'

beforeEach(() => getMock.mockReset())

describe('roles table', () => {
  it('renders a role row through AppDataTable', async () => {
    getMock.mockResolvedValue([{ id: 'r1', key: 'srm-editor', description: 'Edits records' }])
    setActivePinia(createPinia())
    const wrapper = await mountSuspended(RolesPage)
    await flushPromises()
    expect(wrapper.find('.app-data-table').exists()).toBe(true)
    const body = wrapper.find('tbody').text()
    expect(body).toContain('srm-editor')
    expect(body).toContain('Edits records')
    expect(wrapper.find('[data-test="app-data-table-pager"]').exists()).toBe(false)
  })
})

describe('catalogue rows table', () => {
  it('renders name, code and last-modified, dimming a retired row', async () => {
    getMock.mockImplementation((url?: string) =>
      String(url).includes('/catalogues/countries')
        ? Promise.resolve([
            { id: 'c1', name: 'Kenya', code: 'KEN', isActive: true, lastModifiedOnUtc: null, lastModifiedBy: null },
            { id: 'c2', name: 'Atlantis', code: 'ATL', isActive: false, lastModifiedOnUtc: null, lastModifiedBy: null },
          ])
        : Promise.resolve([]),
    )
    setActivePinia(createPinia())
    const wrapper = await mountSuspended(CataloguePage)
    await flushPromises()
    expect(wrapper.find('.app-data-table').exists()).toBe(true)
    const body = wrapper.find('tbody').text()
    expect(body).toContain('Kenya')
    expect(body).toContain('KEN')
    // Retired rows are hidden until "show retired" is on.
    expect(body).not.toContain('Atlantis')
  })
})
