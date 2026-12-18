/**
 * Tags on a contact: the form carries them, the edit's FULL REPLACE sends them (an omitted `tagIds` clears every
 * tag server-side), and the directory filters on them. That the profile names them is `ContactProfile.test.ts`'s.
 *
 * The form's binding is read from source, as `partnerFormTags.test.ts` does: the field's behaviour is
 * `CatalogueSelect.test.ts`'s, and what reaches the wire is pinned here through the real `contact-form.ts`.
 *
 * That a retired tag the record holds still shows by name is mounted for real in `ContactFormRetiredTag.test.ts`.
 */
import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { useContactsListStore } from '~~/layers/contacts/stores/useContactsListStore'
import { blankForm, buildContactPayload, formStateFrom } from '~~/layers/contacts/constants/contact-form'
import type { ContactDetail } from '~~/layers/contacts/types/contact'

const URGENT = { id: 't-urgent', name: 'Urgent', code: null }
const DONOR = { id: 't-donor', name: 'Donor', code: null }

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

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  getMock.mockResolvedValue({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 })
})

describe('the contact form carries tags', () => {
  it('starts a new contact with no tags', () => {
    expect(blankForm().tags).toEqual([])
  })

  it('prefills the tags the contact holds, by id', () => {
    expect(formStateFrom(contact({ tags: [URGENT, DONOR] })).tags).toEqual(['t-urgent', 't-donor'])
  })

  it('sends the chosen tags as tagIds', () => {
    const form = formStateFrom(contact({ tags: [URGENT] }))
    form.tags.push('t-donor')
    expect(buildContactPayload(form).tagIds).toEqual(['t-urgent', 't-donor'])
  })

  // Edit is a full replace: a payload without tagIds would wipe the tags of every contact saved from the form.
  it('sends an empty tagIds rather than omitting it', () => {
    expect(buildContactPayload(formStateFrom(contact()))).toHaveProperty('tagIds', [])
  })

  it('does not share the array with the form', () => {
    const form = formStateFrom(contact({ tags: [URGENT] }))
    const payload = buildContactPayload(form)
    form.tags.push('t-donor')
    expect(payload.tagIds).toEqual(['t-urgent'])
  })
})

describe('ContactForm binds tags', () => {
  const src = readFileSync(join(__dirname, '..', 'components', 'ContactForm.vue'), 'utf8')
  const field = () =>
    (src.match(/<CatalogueSelect\b[\s\S]*?\/?>/g) ?? []).find(t => t.includes('catalogue="tag"')) ?? ''

  it('binds the tags through CatalogueSelect as a multiple tag field', () => {
    expect(field()).toMatch(/\bmultiple\b/)
    expect(field()).toMatch(/v-model="form\.tags"/)
  })

  it('loads the tag catalogue for the field to read', () => {
    expect(src).toMatch(/ensureLoaded\(\s*\[[^\]]*'tag'[^\]]*\]/)
  })
})

describe('the contacts directory filters by tag', () => {
  const lastParams = () => getMock.mock.calls.at(-1)![1] as Record<string, unknown>

  it('sends the chosen tags as tagIds', async () => {
    const store = useContactsListStore()
    store.tagIds = ['t-urgent', 't-donor']
    await store.fetch()
    expect(lastParams().tagIds).toEqual(['t-urgent', 't-donor'])
  })

  it('omits tagIds when no tag is chosen', async () => {
    await useContactsListStore().fetch()
    expect(lastParams()).not.toHaveProperty('tagIds')
  })

  it('counts a chosen tag as an active filter', () => {
    const store = useContactsListStore()
    store.tagIds = ['t-urgent']
    expect(store.hasActiveFilters).toBe(true)
  })

  it('clears the tags on reset', async () => {
    const store = useContactsListStore()
    store.tagIds = ['t-urgent']
    await store.resetFilters()
    expect(store.tagIds).toEqual([])
    expect(lastParams()).not.toHaveProperty('tagIds')
  })

  // The tag filter lives in the directory's Filters popover, on the draft it applies at once.
  describe('the directory filters popover', () => {
    const page = readFileSync(join(__dirname, '..', 'components', 'ContactFilters.vue'), 'utf8')

    it('offers a tag filter bound to the draft', () => {
      expect(page).toMatch(/v-model="draft\.tagIds"[\s\S]*?:items="tagFilterItems"/)
      // List rows carry no tags, so nothing on screen can name a retired tag still selected (as on partners).
      expect(page).toMatch(/cat\.optionsForFilter\('tag', draft\.tagIds, \[\]\)/)
      expect(page).not.toMatch(/contacts\.items\.flatMap\(\(row\) => row\.tags\)/)
    })

    it('loads the tag catalogue for the filter', () => {
      expect(page).toMatch(/ensureLoaded\(\[[^\]]*'tag'[^\]]*\]\)/)
    })
  })
})
