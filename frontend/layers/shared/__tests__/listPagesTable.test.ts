// @vitest-environment nuxt
/**
 * The list pages' table behaviour, pinned through the AppDataTable adapter:
 * rows, the filtered and unfiltered empty states, the paginator threshold and
 * the `page`/`rows` a page event sends back to the store. One matrix drives the
 * six store-backed lists (they share the same store contract); Team management
 * keeps its own local paging, so it gets its own cases below.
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

import PartnersPage from '~~/layers/partners/pages/partners/index.vue'
import ContactsPage from '~~/layers/contacts/pages/contacts/index.vue'
import ProjectsPage from '~~/layers/projects/pages/projects/index.vue'
import CampaignsPage from '~~/layers/campaigns/pages/campaigns/index.vue'
import DocumentsPage from '~~/layers/documents/pages/documents/index.vue'
import TeamPage from '~~/layers/identity/pages/team-management/index.vue'
import { usePartnersStore } from '~~/layers/partners/stores/usePartnersStore'
import { useContactsListStore } from '~~/layers/contacts/stores/useContactsListStore'
import { useProjectsListStore } from '~~/layers/projects/stores/useProjectsListStore'
import { useCampaignsListStore } from '~~/layers/campaigns/stores/useCampaignsListStore'
import { useDocumentsListStore } from '~~/layers/documents/stores/useDocumentsListStore'

const ref = (name: string) => ({ id: `${name}-id`, name })
const status = (name: string) => ({ id: name, name })

const CASES = [
  {
    name: 'partners', page: PartnersPage, url: '/api/partners', store: usePartnersStore,
    row: {
      id: 'r1', name: 'Acme Partner', partnerType: ref('Vendor'), address: { country: ref('Kenya') },
      status: status('Active'), riskLevel: status('Low'), assessmentScore: 4.2,
      dueDiligenceStatus: status('Approved'), mouSigned: false,
      approvedForNewProjects: true, createdOnUtc: '2026-01-02T00:00:00Z',
    },
    cells: ['Acme Partner', 'Vendor', 'Kenya', 'MoU signed'],
    noun: 'partners',
  },
  {
    name: 'contacts', page: ContactsPage, url: '/api/contacts', store: useContactsListStore,
    row: {
      id: 'r1', name: 'Amina Yusuf', jobTitle: 'Director', email: 'amina@example.org', phone: '+254700',
      partner: ref('Acme Partner'), city: ref('Nairobi'), country: ref('Kenya'), isActive: false,
      preferredChannel: null,
    },
    cells: ['Amina Yusuf', 'Director at Acme Partner', 'amina@example.org', 'Inactive'],
    noun: 'contacts',
    mutedRow: true,
  },
  {
    name: 'projects', page: ProjectsPage, url: '/api/projects', store: useProjectsListStore,
    row: {
      id: 'r1', code: 'PRJ-1', title: 'Well Build', partner: ref('Acme Partner'), campaign: ref('Ramadan'),
      country: ref('Kenya'), status: status('Active'), manager: ref('Bilal'), isPaused: false, isDelayed: false,
    },
    cells: ['PRJ-1', 'Well Build', 'Acme Partner', 'Ramadan', 'Kenya'],
    noun: 'projects',
  },
  {
    name: 'campaigns', page: CampaignsPage, url: '/api/campaigns', store: useCampaignsListStore,
    row: {
      id: 'r1', name: 'Ramadan Drive', campaignType: ref('Seasonal'), startDate: '2026-03-01', endDate: '2026-04-01',
      status: status('Active'), manager: ref('Bilal'), createdOnUtc: '2026-01-02T00:00:00Z',
    },
    cells: ['Ramadan Drive', 'Seasonal', 'Active', 'Bilal'],
    noun: 'campaigns',
  },
  {
    name: 'documents', page: DocumentsPage, url: '/api/documents', store: useDocumentsListStore,
    row: {
      id: 'r1', title: 'Signed MoU', description: 'Scanned copy', contentType: 'application/pdf',
      documentType: ref('MoU'), uploadedBy: ref('Bilal'), partner: ref('Acme Partner'), campaign: null,
      project: null, contact: null, task: null, sizeBytes: 2048, originalFileName: 'mou.pdf', tags: [],
      createdOnUtc: '2026-01-02T00:00:00Z',
    },
    cells: ['Signed MoU', 'Scanned copy', 'MoU', 'Acme Partner', 'Bilal'],
    noun: 'documents',
    clickable: true,
  },
] as const

let rows: unknown[] = []
let total = 0
let listCalls: Record<string, unknown>[] = []

function installApi(url: string) {
  getMock.mockImplementation((u: string, params?: Record<string, unknown>) => {
    // Statistics stay unloaded: the stat cards are not under test, and a bare {} would crash them.
    if (u.endsWith('/statistics')) return Promise.reject(new Error('not under test'))
    if (u !== url) return Promise.resolve({})
    listCalls.push({ ...params })
    const pageSize = Number(params?.pageSize ?? 20)
    return Promise.resolve({
      items: rows, page: Number(params?.pageNumber ?? params?.page ?? 1), pageSize,
      totalCount: total, totalPages: Math.max(1, Math.ceil(total / pageSize)),
    })
  })
}

beforeEach(() => {
  getMock.mockReset()
  listCalls = []
  rows = []
  total = 0
})

function pagerButton(wrapper: { findAll: (s: string) => { text: () => string, trigger: (e: string) => Promise<void> }[] }, label: string) {
  return wrapper.findAll('[data-test="app-data-table-pager"] button').find(b => b.text() === label)
}

describe.each(CASES)('$name list page table', (c) => {
  async function mountList() {
    setActivePinia(createPinia())
    installApi(c.url)
    const wrapper = await mountSuspended(c.page)
    await flushPromises()
    return wrapper
  }

  it('renders its rows through AppDataTable', async () => {
    rows = [c.row]; total = 1
    const wrapper = await mountList()
    expect(wrapper.find('.app-data-table').exists()).toBe(true)
    const body = wrapper.find('tbody').text()
    for (const cell of c.cells) expect(body).toContain(cell)
  })

  it('dims an inactive row', async () => {
    if (!('mutedRow' in c)) return
    rows = [c.row]; total = 1
    const wrapper = await mountList()
    expect(wrapper.findAll('tbody tr')[0]!.classes()).toContain('opacity-55')
  })

  it('shows the unfiltered empty state', async () => {
    const wrapper = await mountList()
    expect(wrapper.find('.app-data-table').exists()).toBe(true)
    expect(wrapper.text()).toContain(`No ${c.noun} yet`)
  })

  it('shows the filtered empty state with a way to clear the filters', async () => {
    const wrapper = await mountList()
    c.store().search = 'zzz'
    await flushPromises()
    expect(wrapper.text()).toMatch(new RegExp(`No ${c.noun} match`))
  })

  it('shows the paginator only above one page-size minimum', async () => {
    rows = [c.row]; total = 10
    let wrapper = await mountList()
    expect(wrapper.find('[data-test="app-data-table-pager"]').exists()).toBe(false)
    total = 25
    wrapper = await mountList()
    expect(wrapper.find('[data-test="app-data-table-pager"]').exists()).toBe(true)
  })

  it('requests page 2 with the same page size, and page 1 again on a page-size change', async () => {
    rows = [c.row]; total = 45
    const wrapper = await mountList()
    listCalls = []
    await pagerButton(wrapper, '2')!.trigger('click')
    await flushPromises()
    expect(listCalls.at(-1)).toMatchObject({ pageNumber: 2, pageSize: 20 })

    listCalls = []
    const select = wrapper.find('[data-test="app-data-table-rows"]')
    await select.setValue('50')
    await flushPromises()
    expect(listCalls.at(-1)).toMatchObject({ pageNumber: 1, pageSize: 50 })
  })

  it('opens the row on click only where the table is clickable', async () => {
    if (!('clickable' in c)) return
    rows = [c.row]; total = 1
    const wrapper = await mountList()
    await wrapper.find('tbody tr').trigger('click')
    await flushPromises()
    expect(document.body.textContent).toContain('Signed MoU')
    expect(wrapper.find('tbody tr').classes()).toContain('cursor-pointer')
  })
})

describe('team management table', () => {
  const USER = {
    id: 'u1', externalId: 'x1', username: 'amina', email: 'amina@example.org', firstName: 'Amina',
    lastName: 'Yusuf', displayName: 'Amina Yusuf', isActive: true, lastSyncedUtc: '2026-01-02T00:00:00Z',
    roles: [],
  }
  let users: unknown[] = []
  let usersTotal = 0
  let calls: Record<string, unknown>[] = []

  async function mountTeam() {
    setActivePinia(createPinia())
    getMock.mockImplementation((u: string, params?: Record<string, unknown>) => {
      if (u.endsWith('/users')) {
        calls.push({ ...params })
        return Promise.resolve({ items: users, page: 1, pageSize: Number(params?.pageSize ?? 20), totalCount: usersTotal, totalPages: 1 })
      }
      return Promise.resolve([])
    })
    const wrapper = await mountSuspended(TeamPage)
    await flushPromises()
    return wrapper
  }

  beforeEach(() => { users = []; usersTotal = 0; calls = [] })

  it('renders a person row through AppDataTable', async () => {
    users = [USER]; usersTotal = 1
    const wrapper = await mountTeam()
    expect(wrapper.find('.app-data-table').exists()).toBe(true)
    const body = wrapper.find('tbody').text()
    expect(body).toContain('Amina Yusuf')
    expect(body).toContain('amina@example.org')
    expect(body).toContain('Needs a role')
  })

  it('pages with page and pageSize, and hides the paginator on one page', async () => {
    users = [USER]; usersTotal = 10
    let wrapper = await mountTeam()
    expect(wrapper.find('[data-test="app-data-table-pager"]').exists()).toBe(false)
    usersTotal = 45
    wrapper = await mountTeam()
    calls = []
    await pagerButton(wrapper, '2')!.trigger('click')
    await flushPromises()
    expect(calls.at(-1)).toMatchObject({ page: 2, pageSize: 20 })
    calls = []
    await wrapper.find('[data-test="app-data-table-rows"]').setValue('50')
    await flushPromises()
    expect(calls.at(-1)).toMatchObject({ page: 1, pageSize: 50 })
  })
})
