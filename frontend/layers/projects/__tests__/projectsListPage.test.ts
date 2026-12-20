// @vitest-environment nuxt
/**
 * The projects list: Project (code first), Partner · campaign, Run and Status,
 * the whole row opening the project. The bar holds the search, the working
 * statuses as segments and the Filters popover. On a phone: carousel figures,
 * a sheet, a list with Load more. Table mechanics shared with the other lists
 * live in listPagesTable.test.ts.
 */
import { afterAll, afterEach, beforeAll, beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

// See UserMenu.test.ts: the identity layer's route middleware hangs on the real useAuth().
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {}, handleAuthFailure: async () => {} }))

const getMock = vi.hoisted(() => vi.fn())
const navigateMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true, id: { value: 'u1' } }))
mockNuxtImport('navigateTo', () => navigateMock)
const screen = vi.hoisted(() => ({ phone: false }))
mockNuxtImport('useMediaQuery', () => (q: string) => ref(q.includes('767') ? screen.phone : false))

import ProjectsPage from '~~/layers/projects/pages/projects/index.vue'
import { useProjectsListStore } from '~~/layers/projects/stores/useProjectsListStore'

const ref_ = (id: string, name: string) => ({ id, name })

const ROW = {
  id: 'r1',
  code: '2026-WIN-SYR-01',
  year: 2026,
  title: 'Winter kits for Idlib camps',
  projectType: ref_('t1', 'Relief'),
  campaign: ref_('c1', 'Winter Warmth Appeal'),
  partner: ref_('p1', 'Idlib Relief Partners'),
  manager: ref_('u9', 'Leila Mansour'),
  country: ref_('k1', 'Syria'),
  priority: ref_('Urgent', 'Urgent'),
  status: ref_('InProgress', 'In Progress'),
  isPaused: false,
  isDelayed: false,
  startDate: '2026-11-01',
  endDate: '2027-02-28',
  isOngoing: false,
  createdOnUtc: '2026-10-01T00:00:00Z',
}

const STATS = {
  total: 126, paused: 7, delayed: 5, beneficiaries: 48250, targetQuantity: 312400,
  generatedAt: '2026-12-01T00:00:00Z', byStatus: [], byPriority: [], byType: [], byCountry: [],
}

function serve(items: unknown[], totalCount = items.length) {
  getMock.mockImplementation((u: string, params: Record<string, unknown> = {}) => {
    if (u.endsWith('/statistics')) return Promise.resolve(STATS)
    if (u !== '/api/projects') return Promise.resolve([])
    const n = Number(params.pageNumber ?? 1)
    return Promise.resolve({ items, page: n, pageSize: 20, totalCount, totalPages: Math.max(1, Math.ceil(totalCount / 20)) })
  })
}

// The run reads today: pin it to 1 Dec 2026.
beforeAll(() => {
  vi.useFakeTimers({ toFake: ['Date'] })
  vi.setSystemTime(new Date(2026, 11, 1, 10))
})
afterAll(() => vi.useRealTimers())

beforeEach(() => {
  screen.phone = false
  navigateMock.mockReset()
  getMock.mockReset()
  serve([ROW])
})

/** The page runs on the Nuxt app's pinia, which outlives a test: empty the filters. */
afterEach(() => {
  Object.assign(useProjectsListStore(), {
    search: '', status: null, priority: null, projectTypeIds: [], countryIds: [], tagIds: [], from: null, to: null, pageNumber: 1,
  })
})

async function mountList() {
  setActivePinia(createPinia())
  const wrapper = await mountSuspended(ProjectsPage)
  await flushPromises()
  return wrapper
}

describe('projects list figures', () => {
  it('says the unit of the two sums', async () => {
    const wrapper = await mountList()
    const stats = wrapper.find('[data-testid="projects-stats"]').text()
    expect(stats).toContain('48,250')
    expect(stats).toContain('people')
    expect(stats).toContain('312,400')
    expect(stats).toContain('units')
  })
})

describe('projects list rows', () => {
  it('shows Project, Partner · campaign, Run and Status: no Manager column', async () => {
    const wrapper = await mountList()
    const headers = wrapper.findAll('thead th').map((th) => th.text()).filter(Boolean)
    expect(headers).toEqual(['Project', 'Partner · campaign', 'Run', 'Status'])
    expect(wrapper.find('tbody').text()).not.toContain('Leila Mansour')
  })

  it('leads with the code, the country beside it and the title under it', async () => {
    const wrapper = await mountList()
    const cell = wrapper.find('tbody [data-test="project-cell"]')
    expect(cell.find('[data-test="project-code"]').text()).toBe('2026-WIN-SYR-01')
    expect(cell.text()).toContain('Syria')
    expect(cell.find('a').attributes('href')).toBe('/projects/r1')
    expect(cell.find('a').text()).toBe('Winter kits for Idlib camps')
  })

  it('marks only a high or urgent priority', async () => {
    let wrapper = await mountList()
    expect(wrapper.find('tbody [data-test="project-priority"]').text()).toBe('Urgent')

    serve([{ ...ROW, priority: ref_('Medium', 'Medium') }])
    wrapper = await mountList()
    expect(wrapper.find('tbody [data-test="project-priority"]').exists()).toBe(false)
  })

  it('links the partner and the campaign on their own, without opening the project', async () => {
    const wrapper = await mountList()
    const partner = wrapper.find('tbody [data-test="project-partner"]')
    const campaign = wrapper.find('tbody [data-test="project-campaign"]')
    expect(partner.attributes('href')).toBe('/partners/p1')
    expect(partner.text()).toBe('Idlib Relief Partners')
    expect(campaign.attributes('href')).toBe('/campaigns/c1')
    expect(campaign.text()).toBe('Winter Warmth Appeal')

    await partner.trigger('click')
    expect(navigateMock).not.toHaveBeenCalledWith('/projects/r1')
  })

  it('reads the run: the window, the days left and the share elapsed', async () => {
    const wrapper = await mountList()
    const run = wrapper.find('tbody [data-test="project-run"]')
    expect(run.attributes('data-tone')).toBe('running')
    expect(run.text()).toContain('89 days left')
    expect(run.find('[data-test="project-run-fill"]').attributes('style')).toContain('width: 26%')
  })

  it('takes Delayed from the row flag, in the run and not as a chip', async () => {
    serve([{ ...ROW, startDate: '2026-10-12', endDate: '2026-11-20', isDelayed: true }])
    const wrapper = await mountList()
    const run = wrapper.find('tbody [data-test="project-run"]')
    expect(run.attributes('data-tone')).toBe('overdue')
    expect(run.text()).toContain('Delayed · 11 days')
    expect(wrapper.find('tbody [data-test="project-status"]').text()).toBe('In Progress')
  })

  it('reads a project with no end date as ongoing', async () => {
    serve([{ ...ROW, endDate: null, isOngoing: true }])
    const wrapper = await mountList()
    const run = wrapper.find('tbody [data-test="project-run"]')
    expect(run.text()).toContain('From')
    expect(run.text()).toContain('Ongoing')
  })

  it('says when a project has no dates yet', async () => {
    serve([{ ...ROW, startDate: null, endDate: null, status: ref_('Draft', 'Draft') }])
    const wrapper = await mountList()
    expect(wrapper.find('tbody [data-test="project-run"]').text()).toContain('No dates yet')
  })

  it('opens the project from anywhere on the row', async () => {
    const wrapper = await mountList()
    const row = wrapper.find('tbody tr')
    expect(row.classes()).toContain('cursor-pointer')
    await row.trigger('click')
    expect(navigateMock).toHaveBeenCalledWith('/projects/r1')
  })
})

describe('projects filter bar', () => {
  it('shows search, the working statuses and Filters only', async () => {
    const wrapper = await mountList()
    const bar = wrapper.find('[data-testid="projects-filter-bar"]')
    expect(bar.find('input').exists()).toBe(true)
    const status = bar.find('[aria-label="Status"]')
    expect(status.findAll('button').map((b) => b.text())).toEqual(['All', 'Draft', 'Proposal', 'Planned', 'In progress', 'Completed'])
    expect(bar.text()).toContain('Filters')
    expect(bar.find('[aria-label="Priority"]').exists()).toBe(false)
  })

  it('narrows by status from the bar, at once', async () => {
    const wrapper = await mountList()
    getMock.mockClear()

    const inProgress = wrapper.findAll('[aria-label="Status"] button').find((b) => b.text() === 'In progress')!
    await inProgress.trigger('click')
    await flushPromises()

    expect(useProjectsListStore().status).toBe('InProgress')
    expect(getMock).toHaveBeenCalledWith('/api/projects', expect.objectContaining({ status: 'InProgress', pageNumber: 1 }))
  })

  it('presses no segment while a closed status filters the list', async () => {
    const wrapper = await mountList()
    useProjectsListStore().status = 'Cancelled'
    await flushPromises()
    const pressed = wrapper.findAll('[aria-label="Status"] button').filter((b) => b.attributes('aria-pressed') === 'true')
    expect(pressed).toHaveLength(0)
  })
})

describe('projects list on a phone', () => {
  beforeEach(() => { screen.phone = true })

  const rows = (n: number, from = 0) =>
    Array.from({ length: n }, (_, i) => ({ ...ROW, id: `r${from + i}`, code: `P-${from + i}` }))

  function servePages(pages: Record<number, unknown[]>, totalCount: number) {
    getMock.mockImplementation((u: string, params: Record<string, unknown> = {}) => {
      if (u.endsWith('/statistics')) return Promise.resolve(STATS)
      if (u !== '/api/projects') return Promise.resolve([])
      const n = Number(params.pageNumber ?? 1)
      return Promise.resolve({ items: pages[n] ?? [], page: n, pageSize: 20, totalCount, totalPages: Math.ceil(totalCount / 20) })
    })
  }

  const phoneRow = (w: Awaited<ReturnType<typeof mountList>>) => w.find('[data-testid="projects-phone-row"]')

  it('turns the figures into a carousel', async () => {
    const wrapper = await mountList()
    expect(wrapper.find('[data-testid="projects-stats"]').attributes('data-layout')).toBe('carousel')
  })

  it('holds only the search and the filters button in the bar', async () => {
    const wrapper = await mountList()
    const bar = wrapper.find('[data-testid="projects-filter-bar"]')
    expect(bar.find('[data-test="project-filters-phone-trigger"]').exists()).toBe(true)
    expect(bar.find('[aria-label="Status"]').exists()).toBe(false)
  })

  it('lists projects with no table: code and priority, title, partner · country, status, run', async () => {
    const wrapper = await mountList()
    expect(wrapper.find('table').exists()).toBe(false)
    const row = phoneRow(wrapper)
    expect(row.find('[data-test="project-code"]').text()).toBe('2026-WIN-SYR-01')
    expect(row.find('[data-test="project-priority"]').text()).toBe('Urgent')
    expect(row.text()).toContain('Idlib Relief Partners · Syria')
    expect(row.text()).toContain('In Progress')
    expect(row.find('[data-test="project-run"]').text()).toContain('89 days left')
  })

  it('makes the whole row open the project through its title', async () => {
    const wrapper = await mountList()
    const open = phoneRow(wrapper).find('[data-test="project-open"]')
    expect(open.attributes('href')).toBe('/projects/r1')
    expect(open.text()).toBe('Winter kits for Idlib camps')
    expect(open.classes()).toContain('after:absolute')
    expect(open.classes()).toContain('after:inset-0')
  })

  it('loads the next page under the rows already shown', async () => {
    servePages({ 1: rows(20), 2: rows(5, 20) }, 25)
    const wrapper = await mountList()
    expect(wrapper.find('[data-testid="projects-phone-count"]').text()).toBe('Showing 20 of 25 projects')

    await wrapper.find('[data-testid="projects-load-more"]').trigger('click')
    await flushPromises()

    expect(wrapper.findAll('[data-testid="projects-phone-row"]')).toHaveLength(25)
    expect(wrapper.find('[data-testid="projects-load-more"]').exists()).toBe(false)
  })

  it('still says why the list is empty', async () => {
    serve([])
    const wrapper = await mountList()
    expect(wrapper.text()).toContain('No projects yet')
  })
})

describe('projects list New project action', () => {
  function topbarDock() {
    const el = document.createElement('div')
    el.id = 'app-topbar-actions'
    document.body.appendChild(el)
    return el
  }
  afterEach(() => document.getElementById('app-topbar-actions')?.remove())

  it('is a + in the topbar on a phone', async () => {
    screen.phone = true
    const dock = topbarDock()
    const wrapper = await mountList()
    expect(dock.querySelector('[aria-label="New project"]')).not.toBeNull()
    expect(wrapper.text()).not.toContain('New Project')
    wrapper.unmount()
  })

  it('stays a labelled button in the page on a desktop', async () => {
    const dock = topbarDock()
    const wrapper = await mountList()
    expect(dock.children).toHaveLength(0)
    expect(wrapper.text()).toContain('New Project')
    wrapper.unmount()
  })
})
