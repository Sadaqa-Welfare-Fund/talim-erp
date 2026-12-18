// @vitest-environment nuxt
/**
 * The contacts directory: Contact, Reach and Status, the subtitle naming the
 * role at the partner (the partner a link of its own), and the whole row opens
 * the contact. Table mechanics shared with the other lists (paging, empty
 * states) live in listPagesTable.test.ts.
 */
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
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

import ContactsPage from '~~/layers/contacts/pages/contacts/index.vue'
import { useContactsListStore } from '~~/layers/contacts/stores/useContactsListStore'

const ref_ = (id: string, name: string) => ({ id, name })

const ROW = {
  id: 'c1',
  name: 'Rania Haddad',
  jobTitle: 'Programme Manager',
  email: 'rania@alnoor.org',
  phone: '+962 6 555 0142',
  partner: ref_('p1', 'Al-Noor Relief Society'),
  city: ref_('k1', 'Amman'),
  country: ref_('jo', 'Jordan'),
  preferredChannel: null,
  isActive: true,
}

function serve(items: unknown[], totalCount = items.length) {
  getMock.mockImplementation((u: string, params: Record<string, unknown> = {}) => {
    if (u.endsWith('/statistics')) return Promise.reject(new Error('not under test'))
    if (u !== '/api/contacts') return Promise.resolve({})
    const n = Number(params.pageNumber ?? 1)
    return Promise.resolve({ items, page: n, pageSize: 20, totalCount, totalPages: Math.max(1, Math.ceil(totalCount / 20)) })
  })
}

beforeEach(() => {
  screen.phone = false
  navigateMock.mockReset()
  getMock.mockReset()
  serve([ROW])
})

/** The page runs on the Nuxt app's pinia, which outlives a test: empty the filters. */
afterEach(() => {
  Object.assign(useContactsListStore(), {
    search: '', isActive: true, countryIds: [], languageIds: [], tagIds: [], pageNumber: 1,
  })
})

async function mountList() {
  setActivePinia(createPinia())
  const wrapper = await mountSuspended(ContactsPage)
  await flushPromises()
  return wrapper
}

describe('contacts list rows', () => {
  it('shows Contact, Reach and Status: no Partner or Location column', async () => {
    const wrapper = await mountList()

    const headers = wrapper.findAll('thead th').map((th) => th.text()).filter(Boolean)
    expect(headers).toEqual(['Contact', 'Reach', 'Status'])
    expect(wrapper.find('tbody').text()).not.toContain('Amman')
  })

  it('reads the role at the partner under the name', async () => {
    const wrapper = await mountList()

    const subtitle = wrapper.find('[data-test="contact-subtitle"]')
    expect(subtitle.text()).toBe('Programme Manager at Al-Noor Relief Society')
    expect(subtitle.find('[data-test="contact-role-icon"]').exists()).toBe(true)
  })

  it('links the partner in the subtitle without opening the contact', async () => {
    const wrapper = await mountList()

    const company = wrapper.find('[data-test="contact-subtitle"] a')
    expect(company.attributes('href')).toBe('/partners/p1')
    await company.trigger('click')
    expect(navigateMock).not.toHaveBeenCalledWith('/contacts/c1')
  })

  it('reads the role alone when the contact has no partner', async () => {
    serve([{ ...ROW, partner: null }])
    const wrapper = await mountList()
    expect(wrapper.find('[data-test="contact-subtitle"]').text()).toBe('Programme Manager')
  })

  it('reads the partner alone when the contact has no role', async () => {
    serve([{ ...ROW, jobTitle: null }])
    const wrapper = await mountList()
    expect(wrapper.find('[data-test="contact-subtitle"]').text()).toBe('Al-Noor Relief Society')
  })

  it('says so when there is neither role nor partner', async () => {
    serve([{ ...ROW, jobTitle: null, partner: null }])
    const wrapper = await mountList()
    expect(wrapper.find('[data-test="contact-subtitle"]').text()).toBe('No role or partner on file')
  })

  it('opens the contact from anywhere on the row', async () => {
    const wrapper = await mountList()

    const row = wrapper.find('tbody tr')
    expect(row.classes()).toContain('cursor-pointer')
    await row.trigger('click')

    expect(navigateMock).toHaveBeenCalledWith('/contacts/c1')
  })

  it('emails without opening the contact', async () => {
    const wrapper = await mountList()

    const mail = wrapper.find('tbody a[href^="mailto:"]')
    await mail.trigger('click')
    expect(navigateMock).not.toHaveBeenCalled()
  })
})

/**
 * The bar holds the search, Status as three segments and the Filters trigger.
 * Country, Language and Tags moved into the popover.
 */
describe('contacts filter bar', () => {
  it('shows search, Status and Filters only', async () => {
    const wrapper = await mountList()

    const bar = wrapper.find('[data-testid="contacts-filter-bar"]')
    expect(bar.find('input').exists()).toBe(true)
    const status = bar.find('[aria-label="Status"]')
    expect(status.findAll('button').map((b) => b.text())).toEqual(['Active', 'Inactive', 'All'])
    expect(bar.text()).toContain('Filters')
    expect(bar.text()).not.toContain('Country')
    expect(bar.text()).not.toContain('Language')
    expect(bar.text()).not.toContain('Tags')
  })

  it('narrows to inactive contacts from the bar, at once', async () => {
    const wrapper = await mountList()
    getMock.mockClear()

    const inactive = wrapper.findAll('[aria-label="Status"] button').find((b) => b.text() === 'Inactive')!
    await inactive.trigger('click')
    await flushPromises()

    expect(useContactsListStore().isActive).toBe(false)
    expect(getMock).toHaveBeenCalledWith('/api/contacts', expect.objectContaining({ isActive: false, pageNumber: 1 }))
  })

  it('All widens back to every contact', async () => {
    const wrapper = await mountList()
    useContactsListStore().isActive = true
    await flushPromises()
    getMock.mockClear()

    const all = wrapper.findAll('[aria-label="Status"] button').find((b) => b.text() === 'All')!
    await all.trigger('click')
    await flushPromises()

    expect(useContactsListStore().isActive).toBeUndefined()
    expect(getMock).toHaveBeenCalledWith('/api/contacts', expect.not.objectContaining({ isActive: expect.anything() }))
  })
})

describe('contacts list on a phone', () => {
  beforeEach(() => { screen.phone = true })

  const rows = (n: number, from = 0) =>
    Array.from({ length: n }, (_, i) => ({ ...ROW, id: `c${from + i}`, name: `Contact ${from + i}` }))

  function servePages(pages: Record<number, unknown[]>, totalCount: number) {
    getMock.mockImplementation((u: string, params: Record<string, unknown> = {}) => {
      if (u.endsWith('/statistics')) return Promise.reject(new Error('not under test'))
      if (u !== '/api/contacts') return Promise.resolve({})
      const n = Number(params.pageNumber ?? 1)
      return Promise.resolve({ items: pages[n] ?? [], page: n, pageSize: 20, totalCount, totalPages: Math.ceil(totalCount / 20) })
    })
  }

  const phoneRow = (w: Awaited<ReturnType<typeof mountList>>) => w.find('[data-testid="contacts-phone-row"]')

  it('turns the figures into a carousel', async () => {
    const wrapper = await mountList()
    const strip = wrapper.find('[data-testid="contacts-stats"]')
    expect(strip.attributes('data-layout')).toBe('carousel')
    expect(strip.classes()).toContain('snap-x')
  })

  it('keeps the figures a grid on a desktop', async () => {
    screen.phone = false
    const wrapper = await mountList()
    expect(wrapper.find('[data-testid="contacts-stats"]').attributes('data-layout')).toBe('grid')
  })

  it('holds only the search and the filters button in the bar', async () => {
    const wrapper = await mountList()
    const bar = wrapper.find('[data-testid="contacts-filter-bar"]')
    expect(bar.find('input').exists()).toBe(true)
    expect(bar.find('[data-test="contact-filters-phone-trigger"]').exists()).toBe(true)
    expect(bar.find('[aria-label="Status"]').exists()).toBe(false)
  })

  it('lists contacts with no table, role and partner a line each', async () => {
    const wrapper = await mountList()
    expect(wrapper.find('table').exists()).toBe(false)

    const subtitle = phoneRow(wrapper).find('[data-test="contact-subtitle"]')
    expect(subtitle.find('[data-test="contact-role-icon"]').exists()).toBe(true)
    expect(subtitle.find('[data-test="contact-partner-icon"]').exists()).toBe(true)
    expect(subtitle.text()).toContain('Programme Manager')
    expect(subtitle.find('a').attributes('href')).toBe('/partners/p1')
  })

  it('makes the whole row open the contact through its name', async () => {
    const wrapper = await mountList()
    const open = phoneRow(wrapper).find('[data-test="contact-open"]')
    expect(open.attributes('href')).toBe('/contacts/c1')
    expect(open.classes()).toContain('after:absolute')
    expect(open.classes()).toContain('after:inset-0')
  })

  it('reaches the contact by email or phone from the row', async () => {
    const wrapper = await mountList()
    const row = phoneRow(wrapper)
    expect(row.find('[aria-label="Email Rania Haddad"]').attributes('href')).toBe('mailto:rania@alnoor.org')
    expect(row.find('[aria-label="Call Rania Haddad"]').attributes('href')).toMatch(/^tel:/)
  })

  it('offers only the channels the contact has', async () => {
    serve([{ ...ROW, phone: null }])
    const wrapper = await mountList()
    expect(phoneRow(wrapper).find('[aria-label="Call Rania Haddad"]').exists()).toBe(false)
  })

  it('marks an inactive contact', async () => {
    serve([{ ...ROW, isActive: false }])
    const wrapper = await mountList()
    expect(phoneRow(wrapper).text()).toContain('Inactive')
  })

  it('loads the next page under the rows already shown', async () => {
    servePages({ 1: rows(20), 2: rows(5, 20) }, 25)
    const wrapper = await mountList()
    expect(wrapper.find('[data-testid="contacts-phone-count"]').text()).toBe('Showing 20 of 25 contacts')

    await wrapper.find('[data-testid="contacts-load-more"]').trigger('click')
    await flushPromises()

    expect(wrapper.findAll('[data-testid="contacts-phone-row"]')).toHaveLength(25)
    expect(wrapper.find('[data-testid="contacts-load-more"]').exists()).toBe(false)
  })

  it('still says why the list is empty', async () => {
    serve([])
    const wrapper = await mountList()
    expect(wrapper.text()).toContain('No contacts yet')
  })
})

describe('contacts list New contact action', () => {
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

    const plus = dock.querySelector('[aria-label="New contact"]')
    expect(plus).not.toBeNull()
    expect(wrapper.text()).not.toContain('New Contact')
    wrapper.unmount()
  })

  it('stays a labelled button in the page on a desktop', async () => {
    const dock = topbarDock()
    const wrapper = await mountList()

    expect(dock.children).toHaveLength(0)
    expect(wrapper.text()).toContain('New Contact')
    wrapper.unmount()
  })
})
