// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { ref } from 'vue'

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, post: vi.fn(), del: vi.fn() }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => true, id: { value: 'u1' } }))

// `phone` is below md: the roster becomes a list of tappable rows.
const screen = vi.hoisted(() => ({ phone: false }))
mockNuxtImport('useMediaQuery', () => (q: string) => ref(q.includes('767') ? screen.phone : false))
const navigateMock = vi.hoisted(() => vi.fn())
mockNuxtImport('navigateTo', () => navigateMock)

import PartnerContactsPanel from '~~/layers/contacts/components/PartnerContactsPanel.vue'

const CREATE_STUB = { props: ['visible', 'partnerId', 'partnerName'], template: '<div data-test="contact-create" />' }
const NOTES_STUB = { props: ['ownerKind', 'ownerId', 'ownerName', 'deferCreate'], template: '<div data-test="notes-panel" />' }
const NOTE_CREATE_STUB = { props: ['visible', 'ownerKind', 'ownerId', 'ownerName'], template: '<div data-test="note-create" />' }

function contactPage(overrides: Record<string, unknown> = {}) {
  return { items: [], page: 1, pageSize: 5, totalCount: 0, totalPages: 0, ...overrides }
}

const CONTACT_ROW = {
  id: 'ct1',
  name: 'Jane Doe',
  jobTitle: 'Program Officer',
  email: 'jane@example.org',
  phone: '+90 555 000 0000',
  preferredChannel: { id: 'Email', name: 'Email' },
  city: { id: 'IST', name: 'Istanbul' },
  country: { id: 'TR', name: 'Türkiye' },
  isActive: false,
}

async function mountPanel() {
  setActivePinia(createPinia())
  const wrapper = await mountSuspended(PartnerContactsPanel, {
    props: { partnerId: 'p1', partnerName: 'Acme', writable: true },
    global: { stubs: { ContactCreateModal: CREATE_STUB, NotesPanel: NOTES_STUB, NoteCreateModal: NOTE_CREATE_STUB } },
  })
  await flushPromises()
  return wrapper
}

beforeEach(() => {
  screen.phone = false
  navigateMock.mockReset()
  getMock.mockReset()
  getMock.mockImplementation((url: string) =>
    url === '/api/contacts' ? Promise.resolve(contactPage({ items: [CONTACT_ROW], totalCount: 1, totalPages: 1 })) : Promise.resolve({}),
  )
})

describe('PartnerContactsPanel', () => {
  it('renders on the AppDataTable adapter', async () => {
    const wrapper = await mountPanel()
    expect(wrapper.find('.app-data-table').exists()).toBe(true)
  })

  it('renders a row with the contact name and reach', async () => {
    const wrapper = await mountPanel()
    const body = wrapper.find('tbody').text()
    expect(body).toContain('Jane Doe')
    expect(body).toContain('Program Officer')
    expect(body).toContain('jane@example.org')
    expect(body).toContain('+90 555 000 0000')
    expect(body).toContain('Inactive')
  })

  it('offers a copy of the email and the phone in the row', async () => {
    const wrapper = await mountPanel()
    const row = wrapper.find('tbody')

    expect(row.find('button[aria-label="Copy email"]').exists()).toBe(true)
    expect(row.find('button[aria-label="Copy phone"]').exists()).toBe(true)
  })

  it('dials the phone without the spaces it is written with', async () => {
    const wrapper = await mountPanel()

    expect(wrapper.find('tbody a[href^="tel:"]').attributes('href')).toBe('tel:+905550000000')
  })

  it('dims an inactive row', async () => {
    const wrapper = await mountPanel()
    expect(wrapper.findAll('tbody tr')[0]!.classes()).toContain('opacity-55')
  })

  it('renders the empty state when there are no contacts', async () => {
    getMock.mockImplementation((url: string) =>
      url === '/api/contacts' ? Promise.resolve(contactPage()) : Promise.resolve({}),
    )
    const wrapper = await mountPanel()
    expect(wrapper.text()).toContain('No contacts yet')
  })
})

describe('PartnerContactsPanel columns', () => {
  it('carries no Location column', async () => {
    const wrapper = await mountPanel()
    const headers = wrapper.findAll('thead th').map((th) => th.text())
    expect(headers).toEqual(expect.arrayContaining(['Contact', 'Reach', 'Status']))
    expect(headers).not.toContain('Location')
    expect(wrapper.find('tbody').text()).not.toContain('Istanbul')
  })
})

describe('PartnerContactsPanel — the whole row opens the contact', () => {
  it('opens the contact from a click anywhere on the row', async () => {
    const wrapper = await mountPanel()
    await wrapper.findAll('tbody tr')[0]!.trigger('click')
    expect(navigateMock).toHaveBeenCalledWith('/contacts/ct1')
  })

  it('leaves the row alone when its Notes button is clicked', async () => {
    const wrapper = await mountPanel()
    await wrapper.find('tbody button[aria-label="Notes for Jane Doe"]').trigger('click')
    expect(navigateMock).not.toHaveBeenCalled()
  })
})

describe('PartnerContactsPanel on a phone', () => {
  beforeEach(() => { screen.phone = true })

  it('lists contacts as rows, not a table', async () => {
    const wrapper = await mountPanel()
    expect(wrapper.find('table').exists()).toBe(false)
    expect(wrapper.findAll('[data-testid="contact-phone-row"]')).toHaveLength(1)
  })

  it('makes the row a link to the contact, carrying name, role and place', async () => {
    const wrapper = await mountPanel()
    const row = wrapper.find('[data-testid="contact-phone-row"]')
    expect(row.element.tagName).toBe('A')
    expect(row.attributes('href')).toBe('/contacts/ct1')
    expect(row.text()).toContain('Jane Doe')
    expect(row.text()).toContain('Program Officer')
    expect(row.text()).toContain('Istanbul')
    expect(row.text()).toContain('Inactive')
  })

  it('puts email and call one tap away, beside the row and not inside it', async () => {
    const wrapper = await mountPanel()
    const actions = wrapper.find('[data-testid="contact-phone-actions"]')
    expect(actions.find('a[href="mailto:jane@example.org"]').exists()).toBe(true)
    expect(actions.find('a[href="tel:+905550000000"]').exists()).toBe(true)
    // A link inside a link is invalid HTML and steals the row's tap.
    expect(wrapper.find('[data-testid="contact-phone-row"] a').exists()).toBe(false)
  })
})
