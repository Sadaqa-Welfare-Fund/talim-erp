// @vitest-environment nuxt
/**
 * A list whose read FAILED must not say it is empty. Every list page prints
 * the failed statement (alert tone, retry) when its list request rejects, and
 * the retry re-runs the store's fetch. The empty statement is reserved for a
 * read that came back with nothing.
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

import PartnersPage from '~~/layers/partners/pages/partners/index.vue'
import ContactsPage from '~~/layers/contacts/pages/contacts/index.vue'
import ProjectsPage from '~~/layers/projects/pages/projects/index.vue'
import CampaignsPage from '~~/layers/campaigns/pages/campaigns/index.vue'
import TasksPage from '~~/layers/tasks/pages/tasks/index.vue'
import DocumentsPage from '~~/layers/documents/pages/documents/index.vue'
import NotesPage from '~~/layers/notes/pages/notes/index.vue'
import InteractionsPage from '~~/layers/interactions/pages/interactions/index.vue'
import TeamPage from '~~/layers/identity/pages/team-management/index.vue'
import NotificationsPage from '~~/layers/notifications/pages/notifications/index.vue'

const CASES = [
  { name: 'partners', page: PartnersPage, url: '/api/partners', failed: 'Partners could not be loaded', empty: 'No partners yet' },
  { name: 'contacts', page: ContactsPage, url: '/api/contacts', failed: 'Contacts could not be loaded', empty: 'No contacts yet' },
  { name: 'projects', page: ProjectsPage, url: '/api/projects', failed: 'Projects could not be loaded', empty: 'No projects yet' },
  { name: 'campaigns', page: CampaignsPage, url: '/api/campaigns', failed: 'Campaigns could not be loaded', empty: 'No campaigns yet' },
  { name: 'tasks', page: TasksPage, url: '/api/tasks', failed: 'Tasks could not be loaded', empty: 'No tasks yet' },
  { name: 'documents', page: DocumentsPage, url: '/api/documents', failed: 'Documents could not be loaded', empty: 'No documents yet' },
  { name: 'notes', page: NotesPage, url: '/api/notes', failed: 'Notes could not be loaded', empty: 'No notes yet' },
  { name: 'interactions', page: InteractionsPage, url: '/api/interactions', failed: 'Activity could not be loaded', empty: 'No activity recorded yet' },
  { name: 'team management', page: TeamPage, url: '/users', failed: 'The directory could not be loaded', empty: 'No users yet' },
  { name: 'notifications', page: NotificationsPage, url: '/api/notifications', failed: 'Notifications could not be loaded', empty: 'No notifications' },
] as const

let listCalls = 0

beforeEach(() => {
  getMock.mockReset()
  listCalls = 0
})

describe.each(CASES)('$name when the list request fails', (c) => {
  async function mountFailing() {
    setActivePinia(createPinia())
    getMock.mockImplementation((u: string) => {
      if (u.endsWith(c.url)) {
        listCalls++
        return Promise.reject(new Error('500'))
      }
      // The statistics band is not under test (its stores hold the failure);
      // catalogues and pickers get an empty answer.
      if (u.endsWith('/statistics')) return Promise.reject(new Error('not under test'))
      return Promise.resolve([])
    })
    const wrapper = await mountSuspended(c.page, { global: { stubs: { NoteEntry: true, InteractionFeed: true } } })
    await flushPromises()
    return wrapper
  }

  it('prints the failed statement, not the empty one', async () => {
    const wrapper = await mountFailing()
    expect(listCalls).toBeGreaterThan(0)
    expect(wrapper.text()).toContain(c.failed)
    expect(wrapper.text()).not.toContain(c.empty)
    expect(wrapper.find('.ledger-bar-alert').exists()).toBe(true)
  })

  it('retries the list request from the statement', async () => {
    const wrapper = await mountFailing()
    const before = listCalls
    const retry = wrapper.findAll('button').find(b => b.text() === 'Try again')
    expect(retry).toBeDefined()
    await retry!.trigger('click')
    await flushPromises()
    expect(listCalls).toBe(before + 1)
  })
})
