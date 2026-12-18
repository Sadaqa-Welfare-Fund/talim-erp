// @vitest-environment nuxt
/**
 * Every list page with a statistics band: when the statistics request fails,
 * the band hatches each figure instead of printing 0 (or spinning a skeleton
 * forever — the pages read "statistics still null" as loading). The stores
 * already hold the failure in `statisticsError`; this pins that the pages
 * pass it on.
 */
import { describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

// See UserMenu.test.ts: the identity layer's route middleware hangs on the real useAuth().
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true, id: { value: 'u1' } }))

import PartnersPage from '~~/layers/partners/pages/partners/index.vue'
import ContactsPage from '~~/layers/contacts/pages/contacts/index.vue'
import ProjectsPage from '~~/layers/projects/pages/projects/index.vue'
import CampaignsPage from '~~/layers/campaigns/pages/campaigns/index.vue'
import TasksPage from '~~/layers/tasks/pages/tasks/index.vue'
import NotesPage from '~~/layers/notes/pages/notes/index.vue'
import DocumentsPage from '~~/layers/documents/pages/documents/index.vue'

const CASES = [
  { name: 'partners', page: PartnersPage },
  { name: 'contacts', page: ContactsPage },
  { name: 'projects', page: ProjectsPage },
  { name: 'campaigns', page: CampaignsPage },
  { name: 'tasks', page: TasksPage },
  { name: 'notes', page: NotesPage },
  { name: 'documents', page: DocumentsPage },
] as const

describe.each(CASES)('$name statistics band', (c) => {
  it('hatches every figure when the statistics request fails', async () => {
    setActivePinia(createPinia())
    getMock.mockImplementation((u: string) => {
      if (u.endsWith('/statistics')) return Promise.reject(new Error('500'))
      return Promise.resolve({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 1 })
    })
    const wrapper = await mountSuspended(c.page, {
      global: { stubs: { NoteEntry: true } },
    })
    await flushPromises()

    const hatched = wrapper.findAll('.ledger-hatch[aria-label="Not available"]')
    expect(hatched.length).toBeGreaterThan(0)
    // No card printed a figure — not 0, not anything.
    expect(wrapper.findAll('.ledger-cell .ledger-figure')).toHaveLength(0)
    expect(wrapper.findAll('.ledger-cell .animate-pulse')).toHaveLength(0)
  })
})
