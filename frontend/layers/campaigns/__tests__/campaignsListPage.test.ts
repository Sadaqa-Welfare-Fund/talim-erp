// @vitest-environment nuxt
/**
 * The campaigns list: Campaign, Run, Manager and Status, the whole row opening
 * the campaign. The bar holds the search, Status as segments and the Filters
 * popover. On a phone: carousel figures, a sheet, a list with Load more.
 * Table mechanics shared with the other lists live in listPagesTable.test.ts.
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

import CampaignsPage from '~~/layers/campaigns/pages/campaigns/index.vue'
import { useCampaignsListStore } from '~~/layers/campaigns/stores/useCampaignsListStore'

const ref_ = (id: string, name: string) => ({ id, name })

const ROW = {
  id: 'r1',
  name: 'Winter Warmth Appeal',
  campaignType: ref_('t1', 'Seasonal appeal'),
  startDate: '2026-11-01',
  endDate: '2027-02-28',
  status: ref_('Active', 'Active'),
  manager: ref_('u9', 'Leila Mansour'),
  createdOnUtc: '2026-10-01T00:00:00Z',
}

function serve(items: unknown[], totalCount = items.length) {
  getMock.mockImplementation((u: string, params: Record<string, unknown> = {}) => {
    if (u.endsWith('/statistics')) return Promise.reject(new Error('not under test'))
    if (u !== '/api/campaigns') return Promise.resolve([])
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
  Object.assign(useCampaignsListStore(), {
    search: '', status: null, campaignTypeIds: [], tagIds: [], from: null, to: null, includeArchived: false, pageNumber: 1,
  })
})

async function mountList() {
  setActivePinia(createPinia())
  const wrapper = await mountSuspended(CampaignsPage)
  await flushPromises()
  return wrapper
}

describe('campaigns list rows', () => {
  it('shows Campaign, Run, Manager and Status: no Created column', async () => {
    const wrapper = await mountList()
    const headers = wrapper.findAll('thead th').map((th) => th.text()).filter(Boolean)
    expect(headers).toEqual(['Campaign', 'Run', 'Manager', 'Status'])
  })

  it('reads the run: the window, the days left and the share elapsed', async () => {
    const wrapper = await mountList()
    const run = wrapper.find('tbody [data-test="campaign-run"]')
    expect(run.attributes('data-tone')).toBe('running')
    expect(run.text()).toContain('89 days left')
    expect(run.find('[data-test="campaign-run-fill"]').attributes('style')).toContain('width: 26%')
  })

  it('flags an active campaign past its end', async () => {
    serve([{ ...ROW, startDate: '2026-03-01', endDate: '2026-11-27' }])
    const wrapper = await mountList()
    const run = wrapper.find('tbody [data-test="campaign-run"]')
    expect(run.attributes('data-tone')).toBe('overdue')
    expect(run.text()).toContain('Past end · 4 days')
  })

  it('says when no manager is assigned yet', async () => {
    serve([{ ...ROW, manager: null }])
    const wrapper = await mountList()
    expect(wrapper.find('tbody').text()).toContain('No manager yet')
  })

  it('opens the campaign from anywhere on the row', async () => {
    const wrapper = await mountList()
    const row = wrapper.find('tbody tr')
    expect(row.classes()).toContain('cursor-pointer')
    await row.trigger('click')
    expect(navigateMock).toHaveBeenCalledWith('/campaigns/r1')
  })
})

describe('campaigns filter bar', () => {
  it('shows search, Status and Filters only', async () => {
    const wrapper = await mountList()
    const bar = wrapper.find('[data-testid="campaigns-filter-bar"]')
    expect(bar.find('input').exists()).toBe(true)
    const status = bar.find('[aria-label="Status"]')
    expect(status.findAll('button').map((b) => b.text())).toEqual(['All', 'Draft', 'Planned', 'Active', 'Completed'])
    expect(bar.text()).toContain('Filters')
    expect(bar.text()).not.toContain('Include archived')
  })

  it('narrows by status from the bar, at once', async () => {
    const wrapper = await mountList()
    getMock.mockClear()

    const planned = wrapper.findAll('[aria-label="Status"] button').find((b) => b.text() === 'Planned')!
    await planned.trigger('click')
    await flushPromises()

    expect(useCampaignsListStore().status).toBe('Planned')
    expect(getMock).toHaveBeenCalledWith('/api/campaigns', expect.objectContaining({ status: 'Planned', pageNumber: 1 }))
  })
})

describe('campaigns list on a phone', () => {
  beforeEach(() => { screen.phone = true })

  const rows = (n: number, from = 0) =>
    Array.from({ length: n }, (_, i) => ({ ...ROW, id: `r${from + i}`, name: `Campaign ${from + i}` }))

  function servePages(pages: Record<number, unknown[]>, totalCount: number) {
    getMock.mockImplementation((u: string, params: Record<string, unknown> = {}) => {
      if (u.endsWith('/statistics')) return Promise.reject(new Error('not under test'))
      if (u !== '/api/campaigns') return Promise.resolve([])
      const n = Number(params.pageNumber ?? 1)
      return Promise.resolve({ items: pages[n] ?? [], page: n, pageSize: 20, totalCount, totalPages: Math.ceil(totalCount / 20) })
    })
  }

  const phoneRow = (w: Awaited<ReturnType<typeof mountList>>) => w.find('[data-testid="campaigns-phone-row"]')

  it('turns the figures into a carousel', async () => {
    const wrapper = await mountList()
    expect(wrapper.find('[data-testid="campaigns-stats"]').attributes('data-layout')).toBe('carousel')
  })

  it('holds only the search and the filters button in the bar', async () => {
    const wrapper = await mountList()
    const bar = wrapper.find('[data-testid="campaigns-filter-bar"]')
    expect(bar.find('[data-test="campaign-filters-phone-trigger"]').exists()).toBe(true)
    expect(bar.find('[aria-label="Status"]').exists()).toBe(false)
  })

  it('lists campaigns with no table: type and manager, status, and the run', async () => {
    const wrapper = await mountList()
    expect(wrapper.find('table').exists()).toBe(false)
    const row = phoneRow(wrapper)
    expect(row.text()).toContain('Seasonal appeal · Leila Mansour')
    expect(row.text()).toContain('Active')
    expect(row.find('[data-test="campaign-run"]').text()).toContain('89 days left')
  })

  it('makes the whole row open the campaign through its name', async () => {
    const wrapper = await mountList()
    const open = phoneRow(wrapper).find('[data-test="campaign-open"]')
    expect(open.attributes('href')).toBe('/campaigns/r1')
    expect(open.classes()).toContain('after:absolute')
    expect(open.classes()).toContain('after:inset-0')
  })

  it('loads the next page under the rows already shown', async () => {
    servePages({ 1: rows(20), 2: rows(5, 20) }, 25)
    const wrapper = await mountList()
    expect(wrapper.find('[data-testid="campaigns-phone-count"]').text()).toBe('Showing 20 of 25 campaigns')

    await wrapper.find('[data-testid="campaigns-load-more"]').trigger('click')
    await flushPromises()

    expect(wrapper.findAll('[data-testid="campaigns-phone-row"]')).toHaveLength(25)
    expect(wrapper.find('[data-testid="campaigns-load-more"]').exists()).toBe(false)
  })

  it('still says why the list is empty', async () => {
    serve([])
    const wrapper = await mountList()
    expect(wrapper.text()).toContain('No campaigns yet')
  })
})

describe('campaigns list New campaign action', () => {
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
    expect(dock.querySelector('[aria-label="New campaign"]')).not.toBeNull()
    expect(wrapper.text()).not.toContain('New Campaign')
    wrapper.unmount()
  })

  it('stays a labelled button in the page on a desktop', async () => {
    const dock = topbarDock()
    const wrapper = await mountList()
    expect(dock.children).toHaveLength(0)
    expect(wrapper.text()).toContain('New Campaign')
    wrapper.unmount()
  })
})
