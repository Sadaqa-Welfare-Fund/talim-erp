// @vitest-environment nuxt
/**
 * ContactProfile — the contact's facts, once each: Reach, Details, Tags and the record line.
 * On a desktop it fills the rail under the identity; on a phone it is the Profile tab.
 *
 * An empty field is not a "—": for a manager it is an "Add …" link to the edit form, and for
 * anyone else it is left out.
 */
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'

const canManage = vi.hoisted(() => ({ value: true }))
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({ get: async () => ({}) }))
mockNuxtImport('useMyAccess', () => () => ({ hasPermission: () => canManage.value, id: { value: 'u1' } }))

import ContactProfile from '~~/layers/contacts/components/ContactProfile.vue'
import type { ContactDetail } from '~~/layers/contacts/types/contact'

function contact(overrides: Partial<ContactDetail> = {}): ContactDetail {
  return {
    id: 'ct1',
    name: 'Jane Doe',
    jobTitle: 'Program Officer',
    email: 'jane@example.org',
    phone: '+90 555 000 0000',
    whatsapp: '+90 555 111 2222',
    emergencyContact: null,
    isActive: true,
    contactType: null,
    preferredChannel: null,
    partner: null,
    city: null,
    country: null,
    languages: [],
    tags: [],
    additionalEmails: [],
    additionalPhones: [],
    createdOnUtc: '2026-01-01T00:00:00Z',
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    ...overrides,
  } as ContactDetail
}

const stubs = {
  AppCopyButton: { props: ['value', 'label'], template: '<button :data-copy="label" :data-value="value" />' },
}

const mountProfile = (c: ContactDetail) => mountSuspended(ContactProfile, { props: { contact: c }, global: { stubs } })

beforeEach(() => {
  canManage.value = true
})

describe('ContactProfile reach', () => {
  it('opens the mail client from the email', async () => {
    const w = await mountProfile(contact())
    expect(w.find('a[href="mailto:jane@example.org"]').exists()).toBe(true)
  })

  it('dials the phone, without the spaces it is written with', async () => {
    const w = await mountProfile(contact())
    expect(w.find('a[href="tel:+905550000000"]').exists()).toBe(true)
  })

  it('opens WhatsApp on the number, in a new tab', async () => {
    const a = (await mountProfile(contact())).find('a[href="https://wa.me/905551112222"]')
    expect(a.attributes('target')).toBe('_blank')
  })

  it('lists each additional email and phone with its own link', async () => {
    const w = await mountProfile(contact({ additionalEmails: ['ops@example.org'], additionalPhones: ['+1 202 555 0100'] }))
    expect(w.find('a[href="mailto:ops@example.org"]').exists()).toBe(true)
    expect(w.find('a[href="tel:+12025550100"]').exists()).toBe(true)
  })

  it('offers a copy of each channel on file', async () => {
    const w = await mountProfile(contact())
    expect(w.find('[data-copy="email"]').attributes('data-value')).toBe('jane@example.org')
    expect(w.find('[data-copy="phone"]').attributes('data-value')).toBe('+90 555 000 0000')
    expect(w.find('[data-copy="WhatsApp"]').attributes('data-value')).toBe('+90 555 111 2222')
  })

  // The rail reads as the contact module's, like every detail identity card; an inactive contact greys it.
  it('colours the channel icons with the contact module colour, grey once inactive', async () => {
    const icon = async (c: ContactDetail) => (await mountProfile(c)).find('[data-channel="email"] .iconify, [data-channel="email"] [name]')
    expect((await icon(contact())).classes()).toContain('text-teal-700')
    expect((await icon(contact({ isActive: false }))).classes()).not.toContain('text-teal-700')
  })

  it('marks the preferred channel', async () => {
    const w = await mountProfile(contact({ preferredChannel: { id: 'Phone', name: 'Phone', code: null } }))
    const preferred = w.findAll('[data-test="reach-preferred"]')
    expect(preferred).toHaveLength(1)
    expect(preferred[0]!.element.closest('[data-channel]')?.getAttribute('data-channel')).toBe('phone')
  })

  it('turns a missing channel into an Add link to the edit form for a manager', async () => {
    const w = await mountProfile(contact({ whatsapp: null }))
    const add = w.find('[data-test="add-whatsapp"]')
    expect(add.text()).toBe('Add WhatsApp')
    expect(add.attributes('href')).toBe('/contacts/ct1/edit')
    expect(w.find('a[href^="https://wa.me/"]').exists()).toBe(false)
  })

  it('shows no dash and no Add link when the reader cannot edit', async () => {
    canManage.value = false
    const w = await mountProfile(contact({ whatsapp: null, emergencyContact: null }))
    expect(w.find('[data-test="add-whatsapp"]').exists()).toBe(false)
    expect(w.find('[data-test="add-emergency"]').exists()).toBe(false)
    expect(w.text()).not.toContain('—')
  })
})

describe('ContactProfile details', () => {
  it('names the location as city and country', async () => {
    const w = await mountProfile(contact({
      city: { id: 'c', name: 'Amman', code: null },
      country: { id: 'j', name: 'Jordan', code: null },
    }))
    expect(w.find('[data-test="detail-location"]').text()).toContain('Amman · Jordan')
  })

  it('joins the languages', async () => {
    const w = await mountProfile(contact({
      languages: [{ id: 'ar', name: 'Arabic', code: null }, { id: 'en', name: 'English', code: null }],
    }))
    expect(w.find('[data-test="detail-languages"]').text()).toContain('Arabic, English')
  })

  it('shows the emergency contact on file', async () => {
    const w = await mountProfile(contact({ emergencyContact: 'Omar · +962 7 9000 0000' }))
    expect(w.find('[data-test="detail-emergency"]').text()).toContain('Omar · +962 7 9000 0000')
  })

  it('offers to add an emergency contact when none is on file', async () => {
    const w = await mountProfile(contact())
    expect(w.find('[data-test="add-emergency"]').attributes('href')).toBe('/contacts/ct1/edit')
  })
})

describe('ContactProfile tags', () => {
  it('renders each tag by name under a Tags label', async () => {
    const w = await mountProfile(contact({ tags: [{ id: 't1', name: 'Urgent', code: null }, { id: 't2', name: 'Donor', code: null }] }))
    const tags = w.find('[data-test="profile-tags"]')
    expect(tags.text()).toContain('Tags')
    expect(tags.text()).toContain('Urgent')
    expect(tags.text()).toContain('Donor')
  })

  it('renders no Tags section for a reader when the contact has none', async () => {
    canManage.value = false
    expect((await mountProfile(contact())).find('[data-test="profile-tags"]').exists()).toBe(false)
  })

  it('renders the empty Tags section for a manager, to add the first one', async () => {
    expect((await mountProfile(contact())).find('[data-test="profile-tags"]').exists()).toBe(true)
  })
})

describe('ContactProfile record', () => {
  it('says when the contact was created', async () => {
    expect((await mountProfile(contact())).find('[data-test="record-created"]').exists()).toBe(true)
  })

  it('leaves out the update line until the contact has been modified', async () => {
    const w = await mountProfile(contact())
    expect(w.find('[data-test="record-updated"]').exists()).toBe(false)
    const edited = await mountProfile(contact({ lastModifiedOnUtc: '2026-02-01T00:00:00Z' }))
    expect(edited.find('[data-test="record-updated"]').exists()).toBe(true)
  })

  // The backend can send an unset `0001-01-01`; that is no date, not year one.
  it('leaves out a created date the backend never set', async () => {
    const w = await mountProfile(contact({ createdOnUtc: '0001-01-01T00:00:00Z' }))
    expect(w.find('[data-test="record-created"]').exists()).toBe(false)
  })
})
