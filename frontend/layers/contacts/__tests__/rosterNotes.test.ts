// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

// The identity layer's `auth.global` route middleware runs on every mounted
// route and, unmocked, calls the real `useAuth()` — which in this
// nuxt-environment sandbox never settles, hanging the whole file's
// `beforeAll` (see UserMenu.test.ts for the same fix). This component has
// nothing to do with auth; this just clears the runway so its own tests can
// mount at all.
mockNuxtImport('useAuth', () => () => ({
  user: { value: null },
  logout: async () => {},
}))

const perms = vi.hoisted(() => ({ value: [] as string[] }))
const getMock = vi.hoisted(() => vi.fn())

mockNuxtImport('useMyAccess', () => () => ({
  hasPermission: (p: string) => perms.value.includes(p),
  id: { value: 'u1' },
}))
mockNuxtImport('useApi', () => () => ({ get: getMock, post: vi.fn(), put: vi.fn(), del: vi.fn() }))

import PartnerContactsPanel from '~~/layers/contacts/components/PartnerContactsPanel.vue'

const CONTACT = {
  id: 'c1',
  name: 'Amina Yusuf',
  jobTitle: null,
  city: { id: 'ci1', name: 'Nairobi', code: null },
  country: { id: 'co1', name: 'Kenya', code: null },
  email: 'a@b.co',
  phone: '123',
  preferredChannel: null,
  contactType: null,
  isActive: true,
  partner: null,
  createdOnUtc: '2026-01-01T00:00:00Z',
}

// Props DECLARED, or they land in attrs and `props()` comes back empty —
// the assertion below would then pass against any stub at all.
const CREATE_STUB = {
  props: ['visible', 'ownerKind', 'ownerId', 'ownerName'],
  template: '<div data-test="note-create" />',
}

const NOTES_STUB = {
  props: ['ownerKind', 'ownerId', 'ownerName'],
  template: '<div data-test="notes-panel" />',
}

async function mountPanel() {
  setActivePinia(createPinia())
  getMock.mockResolvedValue({ items: [CONTACT], page: 1, pageSize: 5, totalCount: 1, totalPages: 1 })
  const wrapper = await mountSuspended(PartnerContactsPanel, {
    props: { partnerId: 'p1', partnerName: 'Aid Co.', writable: true },
    global: {
      stubs: {
        NotesPanel: NOTES_STUB,
        ContactCreateModal: true,
        NoteCreateModal: CREATE_STUB,
        UModal: { template: '<div><slot name="body" /></div>' },
        // Needs a router this mount has no reason to build.
        NuxtLink: { template: '<a><slot /></a>' },
      },
    },
  })
  await flushPromises()
  return wrapper
}

const notesButton = (w: Awaited<ReturnType<typeof mountPanel>>) =>
  w.findAll('button').find((b) => b.attributes('aria-label')?.startsWith('Notes for'))

beforeEach(() => {
  perms.value = ['srm:contacts.read', 'srm:notes.read']
  getMock.mockReset()
})

describe('notes from the contacts roster', () => {
  it('offers a row action to whoever may read notes', async () => {
    const wrapper = await mountPanel()

    expect(notesButton(wrapper)).toBeDefined()
  })

  it('offers nothing to someone who may see contacts but not notes', async () => {
    // Separate permissions. Offering it anyway opens a dialog onto a 403.
    perms.value = ['srm:contacts.read']

    const wrapper = await mountPanel()

    expect(notesButton(wrapper)).toBeUndefined()
  })

  it('offers it on every row, without asking which contacts have notes', async () => {
    const wrapper = await mountPanel()

    // Knowing that in advance costs a request per row, or one unbounded request
    // whose paging would hide the button on exactly the contacts with the
    // oldest notes.
    expect(notesButton(wrapper)).toBeDefined()
    expect(getMock.mock.calls.every((c) => !String(c[0]).includes('/notes'))).toBe(true)
  })

  it('opens the shared panel pointed at that contact', async () => {
    const wrapper = await mountPanel()

    expect(wrapper.find('[data-test="notes-panel"]').exists()).toBe(false)
    await notesButton(wrapper)!.trigger('click')

    const panel = wrapper.findComponent(NOTES_STUB)
    expect(panel.exists()).toBe(true)
    expect(panel.props()).toMatchObject({ ownerKind: 'contact', ownerId: 'c1' })
  })

  it('labels the action, not just an icon', async () => {
    const wrapper = await mountPanel()

    // An icon alone in a roster row is a guess the reader makes on hover, and
    // the button beside it says "Make Primary".
    expect(notesButton(wrapper)!.text()).toContain('Notes')
  })

  it('replaces the listing with the create modal rather than stacking them', async () => {
    const wrapper = await mountPanel()
    await notesButton(wrapper)!.trigger('click')

    wrapper.findComponent(NOTES_STUB).vm.$emit('create-request')
    await flushPromises()

    // One overlay at a time. A modal on a dialog gives the reader two things to
    // dismiss and lets the wrong one take the click.
    expect(wrapper.find('[data-test="notes-panel"]').exists()).toBe(false)
    expect(wrapper.find('[data-test="note-create"]').exists()).toBe(true)
  })

  it('puts the listing back when creation ends, saved or not', async () => {
    const wrapper = await mountPanel()
    await notesButton(wrapper)!.trigger('click')
    wrapper.findComponent(NOTES_STUB).vm.$emit('create-request')
    await flushPromises()

    wrapper.findComponent(CREATE_STUB).vm.$emit('update:visible', false)
    await flushPromises()

    // They were reading notes when they started one. Dropping them on the
    // roster would lose the place they were in.
    expect(wrapper.find('[data-test="note-create"]').exists()).toBe(false)
    expect(wrapper.find('[data-test="notes-panel"]').exists()).toBe(true)
  })

  it('names the contact whose notes these are', async () => {
    const wrapper = await mountPanel()

    await notesButton(wrapper)!.trigger('click')

    // Three owners are in play at once: a partner's page, its contacts tab, one
    // contact's notes. A note written against the wrong one lands in a record
    // almost nobody opens.
    expect(wrapper.text()).toContain('Amina Yusuf')
  })
})
