import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
const putMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, post: postMock, put: putMock }))

import { useContactStore } from '~~/layers/contacts/stores/useContactStore'

const CID = '4f674190-c44b-4894-9401-251910c18890'

function detail(overrides: Record<string, unknown> = {}) {
  return {
    id: CID,
    name: 'Amina Yusuf',
    jobTitle: 'Regional Lead',
    cityId: 'ci-1',
    country: { id: 'c1', name: 'Yemen', code: null },
    email: 'amina@acme.org',
    phone: '+254700000000',
    whatsapp: '+254711111111',
    emergencyContact: null,
    preferredChannel: { id: 'WhatsApp', name: 'WhatsApp', code: null },
    contactType: { id: 'Finance', name: 'Finance', code: null },
    isActive: true,
    languages: [],
    additionalEmails: [],
    additionalPhones: [],
    partner: { id: 'p1', name: 'Bangladesh Foundation' },
    createdOnUtc: '2026-07-21T03:51:44.928884+00:00',
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    ...overrides,
  }
}

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  postMock.mockReset()
  putMock.mockReset()
})

describe('useContactStore.fetchOne', () => {
  it('loads the contact into current', async () => {
    getMock.mockResolvedValue(detail())
    const store = useContactStore()

    await store.fetchOne(CID)

    expect(getMock).toHaveBeenCalledWith(`/api/contacts/${CID}`)
    expect(store.current?.id).toBe(CID)
    expect(store.loading).toBe(false)
    expect(store.error).toBeNull()
  })

  it('degrades to a null contact and records an error on failure, without throwing', async () => {
    getMock.mockRejectedValue(new Error('boom'))
    const store = useContactStore()

    await store.fetchOne(CID)

    expect(store.current).toBeNull()
    expect(store.error).toBeTruthy()
    expect(store.loading).toBe(false)
  })

  it('clears a previously loaded contact while the next load is in flight', async () => {
    getMock.mockResolvedValue(detail())
    const store = useContactStore()
    await store.fetchOne(CID)
    expect(store.current).not.toBeNull()

    getMock.mockRejectedValue(new Error('boom'))
    await store.fetchOne('other')

    expect(store.current).toBeNull()
  })
})

describe('useContactStore.create', () => {
  const payload = {
    name: 'Amina Yusuf',
    cityId: 'ci-1',
    countryId: 'c1',
    contactType: 'Primary',
    email: 'amina@acme.org',
    phone: '+254700000000',
  }

  it('posts a single-entry list to /api/contacts wrapped in the batch envelope and returns the created list', async () => {
    postMock.mockResolvedValue([detail({ name: 'Amina Yusuf' })])
    const store = useContactStore()

    const res = await store.create([payload])

    expect(postMock).toHaveBeenCalledWith('/api/contacts', { contacts: [payload] })
    expect(res.isSuccess).toBe(true)
    expect(res.isSuccess && res.data[0]!.name).toBe('Amina Yusuf')
    // `current` is no longer adopted from create: with a list there is no "the"
    // contact to hold, and nothing depends on it — the caller reads the
    // returned list directly.
    expect(store.current).toBeNull()
  })

  it('sends every payload in the list in one request', async () => {
    const second = { ...payload, name: 'Bilal Omar', email: 'bilal@acme.org' }
    postMock.mockResolvedValue([detail({ name: 'Amina Yusuf' }), detail({ name: 'Bilal Omar' })])
    const store = useContactStore()

    const res = await store.create([payload, second])

    const [, body] = postMock.mock.calls[0]!
    expect(body).toEqual({ contacts: [payload, second] })
    expect(res.isSuccess).toBe(true)
    expect(res.isSuccess && res.data).toHaveLength(2)
  })

  it('returns failure and records an error on a rejected create, without throwing', async () => {
    postMock.mockRejectedValue(new Error('boom'))
    const store = useContactStore()

    const res = await store.create([payload])

    expect(res.isSuccess).toBe(false)
    expect(store.error).toBeTruthy()
    expect(store.loading).toBe(false)
  })

  it('carries the server\'s field-indexed error dictionary through on the failure result', async () => {
    const err = Object.assign(new Error('Validation failed'), {
      data: {
        title: 'One or more validation errors occurred.',
        errors: { 'Contacts[0].Email': ['That address is already in this batch.'] },
      },
    })
    postMock.mockRejectedValue(err)
    const store = useContactStore()

    const res = await store.create([payload])

    expect(res.isSuccess).toBe(false)
    expect(!res.isSuccess && res.errors).toEqual({
      'Contacts[0].Email': ['That address is already in this batch.'],
    })
    expect(store.error).toBe('One or more validation errors occurred.')
  })
})

describe('useContactStore.update', () => {
  const payload = {
    name: 'Amina Yusuf',
    cityId: 'ci-1',
    countryId: 'c1',
    contactType: 'Primary',
    email: 'amina@acme.org',
    phone: '+254700000000',
    preferredChannel: 'Email',
    tagIds: [] as string[],
  }

  it('PUTs to /api/contacts/{id} and adopts the returned contact', async () => {
    putMock.mockResolvedValue(detail({ name: 'Amina Yusuf' }))
    const store = useContactStore()

    const res = await store.update(CID, payload)

    expect(putMock).toHaveBeenCalledWith(`/api/contacts/${CID}`, payload)
    expect(res.isSuccess).toBe(true)
    expect(store.current?.name).toBe('Amina Yusuf')
  })

  it('keeps current on failure and returns a failure result', async () => {
    getMock.mockResolvedValue(detail({ name: 'Original' }))
    const store = useContactStore()
    await store.fetchOne(CID)

    putMock.mockRejectedValue(new Error('boom'))
    const res = await store.update(CID, payload)

    expect(res.isSuccess).toBe(false)
    expect(store.current?.name).toBe('Original') // unchanged
    expect(store.loading).toBe(false)
  })
})

describe('useContactStore.unlinkFromPartner', () => {
  it('unlinks a contact that has no city, country or type', async () => {
    // A read-then-echo PUT: it re-sends the whole contact with partnerId cleared. Every field it echoes has to
    // survive a contact created through the quick path, which supplies none of these three.
    getMock.mockResolvedValue({
      id: 'c1',
      name: 'Amina Yusuf',
      email: 'amina@acme.org',
      phone: '+254700000000',
      city: null,
      country: null,
      contactType: null,
      preferredChannel: null,
      jobTitle: null,
      whatsapp: null,
      emergencyContact: null,
      languages: [],
      additionalEmails: [],
      additionalPhones: [],
      tags: [],
      partner: { id: 'p1', name: 'Crescent Relief' },
      isActive: true,
    })
    putMock.mockResolvedValue({ id: 'c1' })
    const store = useContactStore()

    const res = await store.unlinkFromPartner('c1')

    expect(res.isSuccess).toBe(true)
    const [, body] = putMock.mock.calls[0]!
    expect(body.cityId).toBeNull()
    expect(body.countryId).toBeNull()
    expect(body.contactType).toBeNull()
    expect(body.partnerId).toBeNull()
  })

  it('echoes the tags the contact holds, so unlinking does not clear them', async () => {
    // The PUT replaces the tags too: a body without tagIds would wipe every tag on the contact.
    getMock.mockResolvedValue({
      id: 'c1',
      name: 'Amina Yusuf',
      email: null,
      phone: null,
      city: null,
      country: null,
      contactType: null,
      preferredChannel: null,
      jobTitle: null,
      whatsapp: null,
      emergencyContact: null,
      languages: [],
      additionalEmails: [],
      additionalPhones: [],
      tags: [{ id: 't-1', name: 'Donor' }, { id: 't-2', name: 'Retired' }],
      partner: { id: 'p1', name: 'Crescent Relief' },
      isActive: true,
    })
    putMock.mockResolvedValue({ id: 'c1' })
    const store = useContactStore()

    await store.unlinkFromPartner('c1')

    const [, body] = putMock.mock.calls[0]!
    expect(body.tagIds).toEqual(['t-1', 't-2'])
  })
})

describe('useContactStore.setActive', () => {
  it('posts { isActive } to the active route and adopts the response', async () => {
    postMock.mockResolvedValue(detail({ isActive: false }))
    const store = useContactStore()

    const res = await store.setActive(CID, false)

    expect(postMock).toHaveBeenCalledWith(`/api/contacts/${CID}/active`, { isActive: false })
    expect(res.isSuccess).toBe(true)
    expect(store.current?.isActive).toBe(false)
  })

  it('leaves current untouched and returns failure on error', async () => {
    getMock.mockResolvedValue(detail({ isActive: true }))
    const store = useContactStore()
    await store.fetchOne(CID)
    expect(store.current?.isActive).toBe(true)

    postMock.mockRejectedValue(new Error('boom'))
    const res = await store.setActive(CID, false)

    expect(res.isSuccess).toBe(false)
    expect(store.current?.isActive).toBe(true) // unchanged
    expect(store.loading).toBe(false)
  })
})

describe('useContactStore.setTags', () => {
  const TAG = { id: 'a1d6c0f2-6f2e-4a4b-9d43-6a9b9a0e7c11', name: 'Donor' }

  it('PUTs only the tag ids to the tags endpoint and adopts the returned contact', async () => {
    const returned = { ...detail(), tags: [TAG] }
    putMock.mockResolvedValue(returned)
    const store = useContactStore()

    const res = await store.setTags(CID, [TAG.id])

    expect(putMock).toHaveBeenCalledWith(`/api/contacts/${CID}/tags`, { tagIds: [TAG.id] })
    expect(res.isSuccess).toBe(true)
    expect(store.current?.tags).toEqual([TAG])
  })

  it('leaves the read flag alone, so the page does not drop to its spinner', async () => {
    let seen: boolean | undefined
    const store = useContactStore()
    putMock.mockImplementation(async () => {
      seen = store.loading
      return { ...detail(), tags: [] }
    })

    await store.setTags(CID, [])

    expect(seen).toBe(false)
  })

  it('reports the failure without touching the contact', async () => {
    putMock.mockRejectedValue(new Error('A retired tag cannot be newly assigned.'))
    const store = useContactStore()

    const res = await store.setTags(CID, [TAG.id])

    expect(res.isSuccess).toBe(false)
    expect(res.isSuccess ? undefined : res.error).toBe('A retired tag cannot be newly assigned.')
    expect(store.current).toBeNull()
  })
})
