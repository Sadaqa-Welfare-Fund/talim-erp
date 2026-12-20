import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const postMock = vi.hoisted(() => vi.fn())
const putMock = vi.hoisted(() => vi.fn())
const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, post: postMock, put: putMock }))

import { useContactStore } from '~~/layers/contacts/stores/useContactStore'
import { usePartnerStore } from '~~/layers/partners/stores/usePartnerStore'
import {
  buildContactPayload,
  formStateFrom,
  validateContactForm,
} from '~~/layers/contacts/constants/contact-form'
import type { ContactDetail } from '~~/layers/contacts/types/contact'

const CITY = { id: 'ci-nbo', name: 'Nairobi', code: null }
const COUNTRY = { id: 'co-ke', name: 'Kenya', code: null }

beforeEach(() => {
  setActivePinia(createPinia())
  postMock.mockReset()
  putMock.mockReset()
  getMock.mockReset()
  postMock.mockResolvedValue([{ id: 'x' }])
  putMock.mockResolvedValue({ id: 'x' })
})

describe('the location pair reaches the wire as ids', () => {
  it('a contact create carries cityId and no free-text city', async () => {
    const store = useContactStore()

    await store.create([{
      name: 'Amina',
      cityId: CITY.id,
      countryId: COUNTRY.id,
      contactType: 'Primary',
      email: 'a@b.co',
      phone: '123',
    }])

    const body = postMock.mock.calls[0]![1] as { contacts: Record<string, unknown>[] }
    // Free text is accepted as an unknown property and discarded, so a user who
    // typed a city watched it vanish without an error. The store wraps the
    // single-entry list in the batch envelope, so the entry is at `contacts[0]`.
    const [entry] = body.contacts
    expect(entry!.cityId).toBe(CITY.id)
    expect(entry).not.toHaveProperty('city')
  })

  it('submits a contact with no city, country or type', async () => {
    const store = useContactStore()

    await store.create([{
      name: 'Amina Yusuf',
      email: 'amina@acme.org',
      phone: '+254700000000',
      cityId: null,
      countryId: null,
      contactType: null,
    }])

    const body = postMock.mock.calls[0]![1] as { contacts: Record<string, unknown>[] }
    const [entry] = body.contacts
    expect(entry!.cityId).toBeNull()
    expect(entry!.countryId).toBeNull()
    expect(entry!.contactType).toBeNull()
    expect(entry!.name).toBe('Amina Yusuf')
  })

  it('a partner profile update carries addressCityId and no addressCity', async () => {
    const store = usePartnerStore()

    await store.updateProfile('p1', {
      name: 'Aid Co.',
      partnerTypeId: 't1',
      email: null,
      phone: null,
      website: null,
      addressLine1: '12 St',
      addressLine2: null,
      addressCityId: CITY.id,
      addressState: null,
      addressPostalCode: null,
      addressCountryId: COUNTRY.id,
      countryIds: [],
      servedProgramAreaIds: [],
      tagIds: [],
      bankAccounts: [],
    })

    const body = putMock.mock.calls[0]![1] as Record<string, unknown>
    expect(body.addressCityId).toBe(CITY.id)
    expect(body).not.toHaveProperty('addressCity')
  })
})

/**
 * The user story the whole contact-optional-fields plan is named after: a
 * contact created fast (name/email/phone only) is opened later just to add a
 * job title. Nothing else on it — no city, no country, no type, no channel,
 * no language — should stand in the way of that save.
 *
 * This runs the REAL form logic (`formStateFrom` / `validateContactForm` /
 * `buildContactPayload`, extracted to `contact-form.ts` so they are reachable
 * without mounting `ContactForm.vue`), not a hand-written stand-in — a
 * reimplementation in the test would only prove the test's own logic, not
 * the component's.
 */
describe('the edit form saves a job-title-only change on an otherwise-bare contact', () => {
  function bareContact(overrides: Partial<ContactDetail> = {}): ContactDetail {
    return {
      id: 'c1',
      name: 'Amina Yusuf',
      jobTitle: null,
      city: null,
      country: null,
      email: 'amina@acme.org',
      phone: '+254700000000',
      preferredChannel: null,
      contactType: null,
      isActive: true,
      partner: null,
      createdOnUtc: '2026-01-01T00:00:00Z',
      whatsapp: null,
      emergencyContact: null,
      languages: [],
      tags: [],
      additionalEmails: [],
      additionalPhones: [],
      createdBy: null,
      lastModifiedOnUtc: null,
      lastModifiedBy: null,
      ...overrides,
    }
  }

  it('validates clean and carries every absent field through as null', () => {
    const form = formStateFrom(bareContact())
    form.jobTitle = 'Program Lead'

    const errors = validateContactForm(form)
    expect(errors).toEqual({})

    const payload = buildContactPayload(form)
    expect(payload.jobTitle).toBe('Program Lead')
    expect(payload.cityId).toBeNull()
    expect(payload.countryId).toBeNull()
    expect(payload.contactType).toBeNull()
    expect(payload.preferredChannel).toBeNull()
    expect(payload.languageIds).toEqual([])
  })

  it('reaches the wire with the same shape via the store', async () => {
    const store = useContactStore()
    const form = formStateFrom(bareContact())
    form.jobTitle = 'Program Lead'
    expect(validateContactForm(form)).toEqual({})

    await store.update('c1', buildContactPayload(form))

    const body = putMock.mock.calls[0]![1] as Record<string, unknown>
    expect(body.jobTitle).toBe('Program Lead')
    expect(body.cityId).toBeNull()
    expect(body.countryId).toBeNull()
    expect(body.contactType).toBeNull()
    expect(body.preferredChannel).toBeNull()
    expect(body.languageIds).toEqual([])
  })
})
