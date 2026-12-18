// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true, id: { value: 'u1' } }))

import CampaignProjectsPanel from '~~/layers/projects/components/CampaignProjectsPanel.vue'

const CREATE_STUB = { props: ['campaignId', 'campaignName', 'visible'], template: '<div data-test="project-create" />' }

function projectPage(overrides: Record<string, unknown> = {}) {
  return { items: [], page: 1, pageSize: 5, totalCount: 0, totalPages: 0, ...overrides }
}

const PROJECT_ROW = {
  id: 'pr1',
  code: 'PR-002',
  title: 'School Rebuild',
  projectType: { id: 'Infra', name: 'Infrastructure' },
  partner: { id: 'p1', name: 'Acme Foundation' },
  country: { id: 'TR', name: 'Türkiye' },
  status: { id: 'Cancelled', name: 'Cancelled' },
  priority: { id: 'High', name: 'High' },
  isPaused: false,
  isDelayed: false,
  startDate: '2026-01-01',
  endDate: null,
  isOngoing: true,
}

async function mountPanel() {
  setActivePinia(createPinia())
  const wrapper = await mountSuspended(CampaignProjectsPanel, {
    props: { campaignId: 'c1', campaignName: 'Spring Drive', writable: true },
    global: { stubs: { ProjectCreateModal: CREATE_STUB } },
  })
  await flushPromises()
  return wrapper
}

beforeEach(() => {
  getMock.mockReset()
  getMock.mockImplementation((url: string) =>
    url === '/api/projects' ? Promise.resolve(projectPage({ items: [PROJECT_ROW], totalCount: 1, totalPages: 1 })) : Promise.resolve({}),
  )
})

describe('CampaignProjectsPanel', () => {
  it('renders on the AppDataTable adapter', async () => {
    const wrapper = await mountPanel()
    expect(wrapper.find('.app-data-table').exists()).toBe(true)
  })

  it('renders a row with the project code, title, partner, country and timeline', async () => {
    const wrapper = await mountPanel()
    const body = wrapper.find('tbody').text()
    expect(body).toContain('PR-002')
    expect(body).toContain('School Rebuild')
    expect(body).toContain('Acme Foundation')
    expect(body).toContain('Türkiye')
    expect(body).toContain('Ongoing')
  })

  it('dims a cancelled row', async () => {
    const wrapper = await mountPanel()
    expect(wrapper.findAll('tbody tr')[0]!.classes()).toContain('opacity-55')
  })

  it('renders the empty state when there are no projects', async () => {
    getMock.mockImplementation((url: string) =>
      url === '/api/projects' ? Promise.resolve(projectPage()) : Promise.resolve({}),
    )
    const wrapper = await mountPanel()
    expect(wrapper.text()).toContain('No projects')
    expect(wrapper.text()).toContain('This campaign has no projects on record.')
  })
})
