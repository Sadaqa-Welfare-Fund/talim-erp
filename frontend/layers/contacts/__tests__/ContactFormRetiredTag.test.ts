// @vitest-environment nuxt
/**
 * ContactForm in edit mode keeps a tag the contact holds visible by name even after the tag is retired.
 *
 * The catalogue directory lists ACTIVE tags only, so a retired tag is absent from it. The form hands the field the
 * contact's own `{ id, name }` refs (`:initial`), and `optionsWith` appends the missing one marked as retired —
 * without that, the field could not name the value and would show nothing or its bare id.
 */
import { describe, expect, it, vi } from 'vitest'
import { mockNuxtImport, mountSuspended } from '@nuxt/test-utils/runtime'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'

// See UserMenu.test.ts: the identity layer's route middleware hangs on the real useAuth().
mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({
  get: vi.fn(async (url: string) =>
    url === '/api/srm/catalogues'
      ? { tag: [{ id: 't-live', name: 'Donor', code: null }], contactType: [], contactChannel: [], country: [], language: [] }
      : { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 }),
  post: vi.fn(),
}))

import ContactForm from '~~/layers/contacts/components/ContactForm.vue'
import { RETIRED_SUFFIX } from '~~/layers/shared/composables/useCataloguesStore'
import type { ContactDetail } from '~~/layers/contacts/types/contact'

function contact(overrides: Partial<ContactDetail> = {}): ContactDetail {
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

describe('ContactForm edit — a retired tag the contact holds', () => {
  it('stays visible by name, marked as retired, rather than as its bare id', async () => {
    setActivePinia(createPinia())
    Element.prototype.scrollIntoView = vi.fn()
    const w = await mountSuspended(ContactForm, {
      props: { mode: 'edit', initial: contact({ tags: [{ id: 't-old', name: 'Legacy', code: null }] }) },
    })
    await flushPromises()

    expect(w.text()).toContain(`Legacy ${RETIRED_SUFFIX}`)
    expect(w.text()).not.toContain('t-old')
  })
})
