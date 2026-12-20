// @vitest-environment nuxt
import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { ref } from 'vue'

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

const postMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: vi.fn(), post: postMock }))
mockNuxtImport('useAppToast', () => () => ({ success: vi.fn(), error: vi.fn() }))

// `phone` is below md: the modal takes the whole screen.
const screen = vi.hoisted(() => ({ phone: false }))
mockNuxtImport('useMediaQuery', () => (q: string) => ref(q.includes('767') ? screen.phone : false))

import ContactCreateModal from '~~/layers/contacts/components/ContactCreateModal.vue'
import { ModalStub } from '~~/tests/helpers/modal-stub'


async function mountModal(props: { partnerId?: string, partnerName?: string }) {
  const pinia = createPinia()
  setActivePinia(pinia)
  return mountSuspended(ContactCreateModal, {
    props: { visible: true, ...props },
    global: { plugins: [pinia], stubs: { UModal: ModalStub } },
  })
}

/** The four per-row fields, located by their placeholder text. */
const PLACEHOLDERS = {
  name: 'Amina Al-Rashid',
  jobTitle: 'Program Lead',
  email: 'amina@albirr.org',
  phone: '+905321234567',
} as const

/** Sets one row's fields, scoped to that row so identical placeholders across rows don't collide. */
async function setRow(
  wrapper: VueWrapper,
  index: number,
  values: Partial<Record<keyof typeof PLACEHOLDERS, string>>,
) {
  const row = wrapper.findAll('[data-testid="contact-row"]')[index]!
  for (const [field, value] of Object.entries(values)) {
    await row.find(`input[placeholder="${PLACEHOLDERS[field as keyof typeof PLACEHOLDERS]}"]`).setValue(value)
  }
}

/**
 * Clicks "Create Contact" and waits for the submit's async work to settle.
 * Matched by UButton's own root marker (`data-slot="base"`), not a component
 * name — Nuxt UI components resolve only through the real Nuxt app, so this
 * suite can't import the component to match against.
 */
async function submit(wrapper: VueWrapper) {
  await wrapper.findAll('button[data-slot="base"]')
    .find((b) => b.text().includes('Create Contact'))!.trigger('click')
  await flushPromises()
}

/** The visible text of one row — including any error message rendered inside it. */
function rowText(wrapper: VueWrapper, index: number): string {
  return wrapper.findAll('[data-testid="contact-row"]')[index]!.text()
}

/** Simulates the modal closing (the opener flips `visible` off). */
async function close(wrapper: VueWrapper) {
  await wrapper.setProps({ visible: false })
}

/** Simulates the modal reopening — flips `visible` back on and fires the modal's `enter`, as UModal does on opening. */
async function open(wrapper: VueWrapper) {
  await wrapper.setProps({ visible: true })
  await wrapper.findComponent(ModalStub).vm.$emit('enter')
  await flushPromises()
}

/**
 * Builds a rejection shaped like `useApi`'s: a thrown error whose `.data` is
 * the parsed `ProblemDetails` body — the same shape `useContactStore.create`
 * reads `errors` off of.
 */
function problemDetails(errors: Record<string, string[]>) {
  return Object.assign(new Error('One or more validation errors occurred.'), {
    data: { title: 'One or more validation errors occurred.', status: 422, errors },
  })
}

beforeEach(() => {
  screen.phone = false
  postMock.mockReset()
  // The store returns the batch envelope's list; the modal reads it as `res.data`.
  postMock.mockResolvedValue([{ id: 'c1', name: 'Amina Yusuf' }])
})

describe('ContactCreateModal — repeater', () => {
  it('creates a contact from the four fields alone', async () => {
    const wrapper = await mountModal({ partnerId: 'p1' })

    await setRow(wrapper, 0, { name: 'Amina Yusuf', email: 'amina@acme.org', phone: '+254700000000' })
    await submit(wrapper)

    expect(postMock).toHaveBeenCalledOnce()
    const [, body] = postMock.mock.calls[0]! as [string, { contacts: Record<string, unknown>[] }]
    expect(body.contacts).toHaveLength(1)
    expect(body.contacts[0]).toMatchObject({
      name: 'Amina Yusuf',
      email: 'amina@acme.org',
      phone: '+254700000000',
      cityId: null,
      countryId: null,
      contactType: null,
      partnerId: 'p1',
    })
  })

  it('submits every row in one request', async () => {
    const wrapper = await mountModal({ partnerId: 'p1' })

    await setRow(wrapper, 0, { name: 'Amina Yusuf', email: 'amina@acme.org', phone: '+254700000000' })
    await wrapper.find('[data-testid="add-row"]').trigger('click')
    await setRow(wrapper, 1, { name: 'Bilal Omar', email: 'bilal@acme.org', phone: '+254700000001' })

    await submit(wrapper)

    expect(postMock).toHaveBeenCalledOnce()
    const [, body] = postMock.mock.calls[0]! as [string, { contacts: Record<string, unknown>[] }]
    expect(body.contacts).toHaveLength(2)
    expect(body.contacts[0]).toMatchObject({ name: 'Amina Yusuf', partnerId: 'p1' })
    expect(body.contacts[1]).toMatchObject({ name: 'Bilal Omar', partnerId: 'p1' })
  })

  it('opens with exactly one row', async () => {
    const wrapper = await mountModal({})

    expect(wrapper.findAll('[data-testid="contact-row"]')).toHaveLength(1)
    // Adding contacts is the common case; opening on three empty rows would ask the user to delete two before
    // doing the ordinary thing.
  })

  it('removes a row and stops sending it', async () => {
    const wrapper = await mountModal({ partnerId: 'p1' })
    await setRow(wrapper, 0, { name: 'Amina Yusuf', email: 'amina@acme.org', phone: '+254700000000' })
    await wrapper.find('[data-testid="add-row"]').trigger('click')
    await setRow(wrapper, 1, { name: 'Bilal Omar', email: 'bilal@acme.org', phone: '+254700000001' })

    await wrapper.findAll('[data-testid="remove-row"]')[1]!.trigger('click')
    await submit(wrapper)

    const [, body] = postMock.mock.calls[0]! as [string, { contacts: Record<string, unknown>[] }]
    expect(body.contacts).toHaveLength(1)
    expect(body.contacts[0]!.name).toBe('Amina Yusuf')
  })

  it('cannot remove the last remaining row', async () => {
    const wrapper = await mountModal({})

    expect(wrapper.findAll('[data-testid="remove-row"]')).toHaveLength(0)
  })

  it('puts an indexed server error on the row that caused it', async () => {
    const wrapper = await mountModal({ partnerId: 'p1' })
    await setRow(wrapper, 0, { name: 'Amina Yusuf', email: 'amina@acme.org', phone: '+254700000000' })
    await wrapper.find('[data-testid="add-row"]').trigger('click')
    await setRow(wrapper, 1, { name: 'Bilal Omar', email: 'bilal@acme.org', phone: '+254700000001' })

    postMock.mockRejectedValue(problemDetails({ 'Contacts[1].Email': ['That address is already in this batch.'] }))
    await submit(wrapper)

    expect(rowText(wrapper, 1)).toContain('That address is already in this batch.')
    expect(rowText(wrapper, 0)).not.toContain('That address is already in this batch.')
  })

  it('surfaces an unindexed server error at the modal level instead of dropping it', async () => {
    const wrapper = await mountModal({ partnerId: 'p1' })
    await setRow(wrapper, 0, { name: 'Amina Yusuf', email: 'amina@acme.org', phone: '+254700000000' })

    postMock.mockRejectedValue(problemDetails({ Contacts: ['At least one contact is required.'] }))
    await submit(wrapper)

    expect(wrapper.find('[data-testid="form-error"]').text()).toContain('At least one contact is required.')
  })

  it('resets its rows on reopen', async () => {
    const wrapper = await mountModal({})
    await wrapper.find('[data-testid="add-row"]').trigger('click')
    expect(wrapper.findAll('[data-testid="contact-row"]')).toHaveLength(2)

    await close(wrapper)
    await open(wrapper)

    expect(wrapper.findAll('[data-testid="contact-row"]')).toHaveLength(1)
  })

  it('surfaces an indexed error for a field the row does not render', async () => {
    const wrapper = await mountModal({ partnerId: 'p1' })
    await setRow(wrapper, 0, { name: 'Amina Yusuf', email: 'amina@acme.org', phone: '+254700000000' })

    // A row renders four fields. PartnerId is not one of them, so a message written into `rowErrors` under
    // that key would be stored where nothing displays it — the user would get only the generic toast.
    postMock.mockRejectedValue(problemDetails({ 'Contacts[0].PartnerId': ['Partner not found.'] }))
    await submit(wrapper)

    const formError = wrapper.find('[data-testid="form-error"]').text()
    expect(formError).toContain('Partner not found.')
    // Named by the row number the heading shows.
    expect(formError).toContain('Contact 1')
  })

  it('stops offering another row at the server cap', async () => {
    const wrapper = await mountModal({ partnerId: 'p1' })

    // Opens with one row, so 49 more reach the 50 the server accepts.
    for (let i = 1; i < 50; i++) await wrapper.find('[data-testid="add-row"]').trigger('click')

    expect(wrapper.findAll('[data-testid="contact-row"]')).toHaveLength(50)
    expect(wrapper.find('[data-testid="add-row"]').attributes('disabled')).toBeDefined()
  })

  it('blocks the submit when a row is invalid, and sends nothing', async () => {
    const wrapper = await mountModal({ partnerId: 'p1' })

    // Email and phone valid, name left empty.
    await setRow(wrapper, 0, { email: 'amina@acme.org', phone: '+254700000000' })
    await submit(wrapper)

    // Not "the request failed" — the request must never leave the browser.
    expect(postMock).not.toHaveBeenCalled()
    expect(rowText(wrapper, 0)).toContain('Name is required')
  })

  it('marks only the invalid row', async () => {
    const wrapper = await mountModal({ partnerId: 'p1' })
    await wrapper.find('[data-testid="add-row"]').trigger('click')

    await setRow(wrapper, 0, { name: 'Amina Yusuf', email: 'amina@acme.org', phone: '+254700000000' })
    await setRow(wrapper, 1, { name: 'Bilal Omar', email: 'not-an-email', phone: '+254700000001' })

    await submit(wrapper)

    expect(postMock).not.toHaveBeenCalled()
    expect(rowText(wrapper, 0)).not.toContain('Enter a valid email address')
    expect(rowText(wrapper, 1)).toContain('Enter a valid email address')
  })
})

describe('ContactCreateModal — phone', () => {
  /** The footer's buttons, by label. */
  function buttons(wrapper: VueWrapper) {
    return wrapper.findAll('button[data-slot="base"]').map((b) => b.text())
  }

  it('opens full screen with one full-width Create button pinned in the footer', async () => {
    screen.phone = true
    const wrapper = await mountModal({ partnerId: 'p1' })

    expect(wrapper.findComponent(ModalStub).attributes('fullscreen')).toBe('true')
    const create = wrapper.find('[data-testid="create-contacts"]')
    expect(create.classes()).toContain('w-full')
    // The header's close button dismisses; a second Cancel would crowd the bar.
    expect(buttons(wrapper)).not.toContain('Cancel')
  })

  it('stays a centred dialog with Cancel on wider screens', async () => {
    const wrapper = await mountModal({ partnerId: 'p1' })

    expect(wrapper.findComponent(ModalStub).attributes('fullscreen')).toBe('false')
    expect(buttons(wrapper)).toContain('Cancel')
  })
})
