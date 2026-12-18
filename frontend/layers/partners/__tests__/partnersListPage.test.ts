// @vitest-environment nuxt
/**
 * The partners list rows: Partner, Country and the onboarding journey, and the
 * whole row opens the partner — not only the name. Table mechanics shared with
 * the other lists (paging, empty states) live in listPagesTable.test.ts.
 */
import { afterEach, describe, expect, it, vi, beforeEach } from 'vitest'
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
// `phone` is below md: the list, the bar and the figures take their phone shape.
const screen = vi.hoisted(() => ({ phone: false }))
mockNuxtImport('useMediaQuery', () => (q: string) => ref(q.includes('767') ? screen.phone : false))

import PartnersPage from '~~/layers/partners/pages/partners/index.vue'
import { usePartnersStore } from '~~/layers/partners/stores/usePartnersStore'

const ref_ = (id: string, name: string) => ({ id, name })

const ROW = {
  id: 'p1',
  name: 'Acme Relief',
  partnerType: ref_('t1', 'NGO'),
  address: { line1: '1 King St', line2: null, city: ref_('c1', 'Nairobi'), state: null, postalCode: null, country: ref_('k1', 'Kenya') },
  status: ref_('Draft', 'Draft'),
  riskLevel: ref_('Low', 'Low'),
  dueDiligenceStatus: ref_('Approved', 'Approved'),
  mouSigned: false,
  approvedForNewProjects: false,
  assessmentScore: 4.2,
  createdOnUtc: '2026-01-02T00:00:00Z',
}

beforeEach(() => {
  screen.phone = false
  navigateMock.mockReset()
  getMock.mockReset()
  getMock.mockImplementation((u: string) => {
    if (u.endsWith('/statistics')) return Promise.reject(new Error('not under test'))
    if (u !== '/api/partners') return Promise.resolve({})
    return Promise.resolve({ items: [ROW], page: 1, pageSize: 20, totalCount: 1, totalPages: 1 })
  })
})

/**
 * mountSuspended runs the page on the Nuxt app's pinia, which outlives a test:
 * a filter one test sets would narrow the next one's list. Empty them after each.
 */
afterEach(() => {
  Object.assign(usePartnersStore(), {
    search: '', status: null, riskLevel: null, partnerTypeId: null, mouSigned: undefined,
    countryIds: [], languageIds: [], servedProgramAreaIds: [], judgedProgramAreaIds: [], redFlagIds: [], tagIds: [],
    sortBy: null, sortDirection: null, pageNumber: 1,
  })
})

async function mountList() {
  setActivePinia(createPinia())
  const wrapper = await mountSuspended(PartnersPage)
  await flushPromises()
  return wrapper
}

describe('partners list rows', () => {
  it('shows Partner, Country, Status and Onboarding', async () => {
    const wrapper = await mountList()

    const headers = wrapper.findAll('thead th').map((th) => th.text()).filter(Boolean)
    expect(headers).toEqual(['Partner', 'Country', 'Status', 'Onboarding'])
  })

  it('reads a not-yet-usable partner as its status and a potential partner', async () => {
    const wrapper = await mountList()

    const status = wrapper.find('[data-testid="partner-status-cell"]')
    expect(status.text()).toContain('Draft')
    expect(status.text()).toContain('Potential partner')
    expect(status.text()).not.toContain('Ready for projects')
  })

  it('reads an active, approved partner as ready for projects', async () => {
    getMock.mockImplementation((u: string) => {
      if (u.endsWith('/statistics')) return Promise.reject(new Error('not under test'))
      if (u !== '/api/partners') return Promise.resolve({})
      const row = { ...ROW, status: ref_('Active', 'Active'), approvedForNewProjects: true }
      return Promise.resolve({ items: [row], page: 1, pageSize: 20, totalCount: 1, totalPages: 1 })
    })
    const wrapper = await mountList()

    const status = wrapper.find('[data-testid="partner-status-cell"]')
    expect(status.text()).toContain('Active')
    expect(status.text()).toContain('Ready for projects')
    expect(status.text()).not.toContain('Potential partner')
  })

  it('marks the location with a pin', async () => {
    const wrapper = await mountList()
    expect(wrapper.find('tbody [data-test="partner-location-icon"]').exists()).toBe(true)
  })

  it('reads the country with its city, and the journey for the row', async () => {
    const wrapper = await mountList()

    const body = wrapper.find('tbody')
    expect(body.text()).toContain('Kenya')
    expect(body.text()).toContain('Nairobi')
    expect(body.find('[role="img"]').attributes('aria-label')).toBe('Onboarding 2/4, MoU signed')
  })

  it('opens the partner from anywhere on the row', async () => {
    const wrapper = await mountList()

    const row = wrapper.find('tbody tr')
    expect(row.classes()).toContain('cursor-pointer')
    await row.trigger('click')

    expect(navigateMock).toHaveBeenCalledWith('/partners/p1')
  })
})

/**
 * The bar holds the search, one filter (Status) and the Filters trigger. Risk,
 * Type and order moved into the popover, so the bar no longer shows their
 * values — the chip row has to.
 */
describe('partners filter bar', () => {
  it('shows search, Status and Filters only', async () => {
    const wrapper = await mountList()

    const bar = wrapper.find('[data-testid="partners-filter-bar"]')
    expect(bar.exists()).toBe(true)
    expect(bar.find('input[type="search"], input').exists()).toBe(true)
    const text = bar.text()
    expect(text).toContain('Status')
    expect(text).toContain('Filters')
    expect(text).not.toContain('Risk')
    expect(text).not.toContain('Type')
    expect(text).not.toContain('Sort')
  })

  it('shows a chip for risk and type, now set in the popover', async () => {
    const wrapper = await mountList()
    const store = usePartnersStore()
    getMock.mockImplementation((u: string) => {
      if (u.includes('catalogue')) return Promise.resolve({ partnerType: [{ id: 't1', name: 'NGO' }] })
      if (u.endsWith('/statistics')) return Promise.reject(new Error('not under test'))
      return Promise.resolve({ items: [ROW], page: 1, pageSize: 20, totalCount: 1, totalPages: 1 })
    })
    store.riskLevel = 'High'
    store.partnerTypeId = 't1'
    await flushPromises()

    const chipRow = wrapper.find('[data-testid="partners-filter-chips"]')
    expect(chipRow.text()).toContain('Risk:')
    expect(chipRow.text()).toContain('High')
    expect(chipRow.text()).toContain('Type:')
  })

  it('removing the risk chip clears it and refetches', async () => {
    const wrapper = await mountList()
    const store = usePartnersStore()
    store.riskLevel = 'High'
    await flushPromises()
    getMock.mockClear()

    await wrapper.find('[aria-label="Remove High"]').trigger('click')
    await flushPromises()

    expect(store.riskLevel).toBeNull()
    expect(getMock).toHaveBeenCalledWith('/api/partners', expect.anything())
  })
})

describe('partners list on a phone', () => {
  beforeEach(() => { screen.phone = true })

  const rows = (n: number, from = 0) =>
    Array.from({ length: n }, (_, i) => ({ ...ROW, id: `p${from + i}`, name: `Partner ${from + i}` }))

  function serve(pages: Record<number, { items: unknown[] }>, totalCount: number) {
    getMock.mockImplementation((u: string, params: Record<string, unknown> = {}) => {
      if (u.endsWith('/statistics')) return Promise.reject(new Error('not under test'))
      if (u !== '/api/partners') return Promise.resolve({})
      const n = Number(params.pageNumber ?? 1)
      return Promise.resolve({ items: pages[n]?.items ?? [], page: n, pageSize: 20, totalCount, totalPages: Math.ceil(totalCount / 20) })
    })
  }

  it('turns the figures into a carousel', async () => {
    const wrapper = await mountList()
    const strip = wrapper.find('[data-testid="partners-stats"]')
    expect(strip.attributes('data-layout')).toBe('carousel')
    expect(strip.classes()).toContain('snap-x')
  })

  it('keeps the figures a grid on a desktop', async () => {
    screen.phone = false
    const wrapper = await mountList()
    expect(wrapper.find('[data-testid="partners-stats"]').attributes('data-layout')).toBe('grid')
  })

  it('holds only the search and the filters button in the bar', async () => {
    const wrapper = await mountList()
    const bar = wrapper.find('[data-testid="partners-filter-bar"]')
    expect(bar.find('input[type="search"], input').exists()).toBe(true)
    expect(bar.find('[data-test="partner-filters-phone-trigger"]').exists()).toBe(true)
    expect(bar.text()).not.toContain('Status')
  })

  it('shows no chip row: the button counts the filters', async () => {
    const wrapper = await mountList()
    usePartnersStore().riskLevel = 'High'
    await flushPromises()
    expect(wrapper.find('[data-test="partner-filters-phone-count"]').text()).toBe('1')
    expect(wrapper.find('[data-testid="partners-filter-chips"]').exists()).toBe(false)
  })

  it('lists partners in two columns, Partner and the journey, with no table', async () => {
    const wrapper = await mountList()
    expect(wrapper.find('table').exists()).toBe(false)
    const row = wrapper.find('[data-testid="partners-phone-row"]')
    expect(row.text()).toContain('Acme Relief')
    expect(row.text()).toContain('Kenya · NGO')
    expect(row.find('[role="img"]').exists()).toBe(true)
  })

  it('marks the location with a pin', async () => {
    const wrapper = await mountList()
    expect(wrapper.find('[data-testid="partners-phone-row"] [data-test="partner-location-icon"]').exists()).toBe(true)
  })

  it('gives the search and the filters button one height', async () => {
    const wrapper = await mountList()
    const bar = wrapper.find('[data-testid="partners-filter-bar"]')
    // The button stretches to the row the search sets, never a fixed square of its own.
    expect(bar.findComponent({ name: 'UInput' }).props('size')).toBe('xl')
    const trigger = bar.find('[data-test="partner-filters-phone-trigger"]')
    expect(trigger.classes()).toContain('self-stretch')
    expect(trigger.classes()).not.toContain('size-11')
  })

  it('makes the whole row a link to the partner', async () => {
    const wrapper = await mountList()
    const row = wrapper.find('[data-testid="partners-phone-row"]')
    expect(row.element.tagName).toBe('A')
    expect(row.attributes('href')).toBe('/partners/p1')
    expect(row.attributes('aria-label')).toBe('Open Acme Relief')
  })

  it('loads the next page under the rows already shown', async () => {
    serve({ 1: { items: rows(20) }, 2: { items: rows(5, 20) } }, 25)
    const wrapper = await mountList()
    expect(wrapper.find('[data-testid="partners-phone-count"]').text()).toBe('Showing 20 of 25 partners')

    await wrapper.find('[data-testid="partners-load-more"]').trigger('click')
    await flushPromises()

    expect(wrapper.findAll('[data-testid="partners-phone-row"]')).toHaveLength(25)
    expect(wrapper.find('[data-testid="partners-phone-count"]').text()).toBe('Showing 25 of 25 partners')
    expect(wrapper.find('[data-testid="partners-load-more"]').exists()).toBe(false)
  })

  it('has no Load more when one page holds everything', async () => {
    const wrapper = await mountList()
    expect(wrapper.find('[data-testid="partners-load-more"]').exists()).toBe(false)
  })

  it('still says why the list is empty', async () => {
    serve({ 1: { items: [] } }, 0)
    const wrapper = await mountList()
    expect(wrapper.text()).toContain('No partners yet')
  })
})

describe('partners list New partner action', () => {
  /** The topbar's dock, as AppTopbar renders it. */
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

    const plus = dock.querySelector('[aria-label="New partner"]')
    expect(plus).not.toBeNull()
    expect(plus!.textContent!.trim()).toBe('')
    expect(wrapper.text()).not.toContain('New Partner')
    wrapper.unmount()
  })

  it('stays a labelled button in the page on a desktop', async () => {
    const dock = topbarDock()
    const wrapper = await mountList()

    expect(dock.children).toHaveLength(0)
    expect(wrapper.text()).toContain('New Partner')
    wrapper.unmount()
  })
})
