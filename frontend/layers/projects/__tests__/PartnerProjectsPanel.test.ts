// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { ref } from 'vue'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true, id: { value: 'u1' } }))

// `phone` is below md: the roster becomes a list of tappable rows.
const screen = vi.hoisted(() => ({ phone: false }))
mockNuxtImport('useMediaQuery', () => (q: string) => ref(q.includes('767') ? screen.phone : false))
const navigateMock = vi.hoisted(() => vi.fn())
mockNuxtImport('navigateTo', () => navigateMock)

import PartnerProjectsPanel from '~~/layers/projects/components/PartnerProjectsPanel.vue'

const CREATE_STUB = { props: ['partnerId', 'partnerName', 'visible'], template: '<div data-test="project-create" />' }

function projectPage(overrides: Record<string, unknown> = {}) {
  return { items: [], page: 1, pageSize: 5, totalCount: 0, totalPages: 0, ...overrides }
}

const PROJECT_ROW = {
  id: 'pr1',
  code: 'PR-001',
  title: 'Clean Water Initiative',
  projectType: { id: 'Infra', name: 'Infrastructure' },
  country: { id: 'TR', name: 'Türkiye' },
  status: { id: 'Cancelled', name: 'Cancelled' },
  priority: { id: 'High', name: 'High' },
  isPaused: false,
  isDelayed: false,
  startDate: '2026-01-01',
  endDate: null,
  isOngoing: true,
}

async function mountPanel(gate: { writable?: boolean, assignable?: boolean } = {}) {
  setActivePinia(createPinia())
  const wrapper = await mountSuspended(PartnerProjectsPanel, {
    props: { partnerId: 'p1', partnerName: 'Acme', writable: gate.writable ?? true, assignable: gate.assignable ?? true },
    global: { stubs: { ProjectCreateModal: CREATE_STUB } },
  })
  await flushPromises()
  return wrapper
}

beforeEach(() => {
  screen.phone = false
  navigateMock.mockReset()
  getMock.mockReset()
  getMock.mockImplementation((url: string) =>
    url === '/api/projects' ? Promise.resolve(projectPage({ items: [PROJECT_ROW], totalCount: 1, totalPages: 1 })) : Promise.resolve({}),
  )
})

describe('PartnerProjectsPanel', () => {
  it('renders on the AppDataTable adapter', async () => {
    const wrapper = await mountPanel()
    expect(wrapper.find('.app-data-table').exists()).toBe(true)
  })

  it('renders a row with the project code, title, country and timeline', async () => {
    const wrapper = await mountPanel()
    const body = wrapper.find('tbody').text()
    expect(body).toContain('PR-001')
    expect(body).toContain('Clean Water Initiative')
    expect(body).toContain('Türkiye')
    expect(body).toContain('Cancelled')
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
    expect(wrapper.text()).toContain('This partner has no projects on record.')
  })

  function createButton(wrapper: Awaited<ReturnType<typeof mountPanel>>) {
    return wrapper.findAll('button').find(b => b.text().includes('Create Project'))!
  }

  it('enables Create Project for an active, approved partner', async () => {
    const wrapper = await mountPanel()
    expect(createButton(wrapper).attributes('disabled')).toBeUndefined()
  })

  it('disables Create Project for a partner not yet usable on projects', async () => {
    const wrapper = await mountPanel({ assignable: false })
    expect(createButton(wrapper).attributes('disabled')).toBeDefined()
  })

  it('disables Create Project for a suspended or archived partner', async () => {
    const wrapper = await mountPanel({ writable: false })
    expect(createButton(wrapper).attributes('disabled')).toBeDefined()
  })
})

describe('PartnerProjectsPanel — the whole row opens the project', () => {
  it('opens the project from a click anywhere on the row', async () => {
    const wrapper = await mountPanel()
    await wrapper.findAll('tbody tr')[0]!.trigger('click')
    expect(navigateMock).toHaveBeenCalledWith('/projects/pr1')
  })
})

describe('PartnerProjectsPanel on a phone', () => {
  beforeEach(() => { screen.phone = true })

  it('lists projects as rows, not a table', async () => {
    const wrapper = await mountPanel()
    expect(wrapper.find('table').exists()).toBe(false)
    expect(wrapper.findAll('[data-testid="project-phone-row"]')).toHaveLength(1)
  })

  it('makes the row a link to the project, carrying code, title, status and period', async () => {
    const wrapper = await mountPanel()
    const row = wrapper.find('[data-testid="project-phone-row"]')
    expect(row.element.tagName).toBe('A')
    expect(row.attributes('href')).toBe('/projects/pr1')
    expect(row.text()).toContain('PR-001')
    expect(row.text()).toContain('Clean Water Initiative')
    expect(row.text()).toContain('Cancelled')
    expect(row.text()).toContain('Ongoing')
  })

  it('dims a cancelled row', async () => {
    const wrapper = await mountPanel()
    expect(wrapper.find('[data-testid="project-phone-row"]').classes()).toContain('opacity-55')
  })
})
