import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
const putMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, post: postMock, put: putMock }))

import { usePartnerStore } from '~~/layers/partners/stores/usePartnerStore'
import type {
  CreatePartnerPayload,
  UpdateCompliancePayload,
  UpdatePartnerProfilePayload,
} from '~~/layers/partners/types/partner'

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  postMock.mockReset()
  putMock.mockReset()
})

function payload(): CreatePartnerPayload {
  return {
    name: 'Crescent Relief Foundation',
    partnerTypeId: '477187bd-1e44-4f19-9fe7-f3d39b66e0d9',
    email: 'contact@crescent.org',
    phone: '+254700000000',
    website: 'https://crescent.org',
    addressLine1: '12 Moi Ave',
    addressLine2: null,
    addressCityId: 'ci-1',
    addressState: null,
    addressPostalCode: null,
    addressCountryId: '714c4732-da7e-47d3-9014-727c7769733b',
    recommendationSummary: null,
    countryIds: ['714c4732-da7e-47d3-9014-727c7769733b'],
    servedProgramAreaIds: ['d35ecda4-8e8f-4085-89be-47dfd0688c9f'],
    programAreaJudgements: [{ programAreaId: 'd35ecda4-8e8f-4085-89be-47dfd0688c9f', role: 'RecommendedFor' }],
    redFlagIds: ['f52d3b65-2308-48ac-9f20-c4d8c26f9639'],
    tagIds: [],
    bankAccounts: [
      { accountNo: '0123456789', accountName: 'Crescent Relief', bankName: 'KCB', branch: 'CBD', address: null, swiftCode: 'KCBLKENX', iban: null, currency: 'USD', isOfficial: true },
    ],
    status: 'Draft',
  }
}

describe('usePartnerStore.create', () => {
  it('posts to /api/partners and returns a success StoreResult with the created partner', async () => {
    postMock.mockResolvedValue({ id: 'new-id', name: 'Crescent Relief Foundation' })
    const store = usePartnerStore()

    const res = await store.create(payload())

    expect(postMock).toHaveBeenCalledOnce()
    const [url, body] = postMock.mock.calls[0]!
    expect(url).toBe('/api/partners')
    // Write payload carries entity ids and enum codes (not names/objects).
    expect(body.partnerTypeId).toBe('477187bd-1e44-4f19-9fe7-f3d39b66e0d9')
    expect(body.countryIds).toEqual(['714c4732-da7e-47d3-9014-727c7769733b'])
    expect(body.status).toBe('Draft')
    expect(body.bankAccounts[0].currency).toBe('USD')

    expect(res.isSuccess).toBe(true)
    if (res.isSuccess) expect(res.data.id).toBe('new-id')
  })

  it('returns a failure StoreResult when the request throws', async () => {
    postMock.mockRejectedValue(new Error('boom'))
    const store = usePartnerStore()

    const res = await store.create(payload())

    expect(res.isSuccess).toBe(false)
    expect(store.current).toBeNull()
  })

  it('propagates the server field errors on a rejected create', async () => {
    // The shape useApi throws: an ofetch error carrying the RFC7807 body on `data`. The form needs the
    // dictionary, not just the message, to put "already exists" on the name field the user is looking at.
    postMock.mockRejectedValue({
      data: {
        title: 'One or more validation errors occurred.',
        errors: { Name: ["A partner named 'Crescent Relief Foundation' already exists."] },
      },
    })

    const res = await usePartnerStore().create(payload())

    expect(res.isSuccess).toBe(false)
    // Narrowed rather than cast: StoreResult is a discriminated union and the assertion above does not narrow it.
    // If this create ever succeeded, failing loudly here is better than a passing test that asserts nothing.
    if (!res.isSuccess) {
      expect(res.errors).toEqual({ Name: ["A partner named 'Crescent Relief Foundation' already exists."] })
    }
  })
})

describe('usePartnerStore.fetchOne', () => {
  it('loads a partner by id via GET /api/partners/{id}', async () => {
    getMock.mockResolvedValue({ id: 'p1', name: 'Crescent' })
    const store = usePartnerStore()

    await store.fetchOne('p1')

    expect(getMock).toHaveBeenCalledWith('/api/partners/p1')
    expect(store.current?.id).toBe('p1')
  })

  it('degrades to a null entity with a recorded error on failure', async () => {
    getMock.mockRejectedValue(new Error('nope'))
    const store = usePartnerStore()

    await store.fetchOne('p1')

    expect(store.current).toBeNull()
    expect(store.error).toBeTruthy()
  })
})

describe('usePartnerStore.changeStatus', () => {
  it('puts the target status and adopts the returned partner without a second read', async () => {
    putMock.mockResolvedValue({ id: 'p1', name: 'Bangladesh Foundation', status: { id: 'Archived', name: 'Archived', code: null } })
    const store = usePartnerStore()

    const res = await store.changeStatus('p1', 'Archived')

    expect(putMock).toHaveBeenCalledWith('/api/partners/p1/status', { status: 'Archived' })
    // 200 carries the full partner — no follow-up GET.
    expect(getMock).not.toHaveBeenCalled()
    expect(store.current?.status.id).toBe('Archived')
    expect(res.isSuccess).toBe(true)
  })

  it('refetches and reports failure when the server rejects the transition', async () => {
    putMock.mockRejectedValue(new Error('Cannot suspend a partner in Archived status'))
    // The rejection means our status was stale; the refetch returns the truth.
    getMock.mockResolvedValue({ id: 'p1', name: 'Bangladesh Foundation', status: { id: 'Archived', name: 'Archived', code: null } })
    const store = usePartnerStore()

    const res = await store.changeStatus('p1', 'Suspended')

    expect(getMock).toHaveBeenCalledWith('/api/partners/p1')
    expect(store.current?.status.id).toBe('Archived')
    expect(res.isSuccess).toBe(false)
    expect(store.error).toBeTruthy()
  })
})

describe('usePartnerStore.setApproval', () => {
  it('puts the approval with its reason and adopts the returned partner', async () => {
    putMock.mockResolvedValue({ id: 'p1', name: 'Bangladesh Foundation', approvedForNewProjects: true })
    const store = usePartnerStore()

    const res = await store.setApproval('p1', true, 'Due diligence passed')

    expect(putMock).toHaveBeenCalledWith('/api/partners/p1/approval', {
      approved: true,
      reason: 'Due diligence passed',
    })
    expect(getMock).not.toHaveBeenCalled()
    expect(store.current?.approvedForNewProjects).toBe(true)
    expect(res.isSuccess).toBe(true)
  })

  it('omits the reason from the body when none is given', async () => {
    putMock.mockResolvedValue({ id: 'p1', name: 'Bangladesh Foundation', approvedForNewProjects: false })
    const store = usePartnerStore()

    await store.setApproval('p1', false)

    expect(putMock).toHaveBeenCalledWith('/api/partners/p1/approval', { approved: false })
  })

  it('leaves the partner untouched and does not refetch on failure', async () => {
    // Seed a loaded partner so we can prove the failure does not disturb it.
    getMock.mockResolvedValue({ id: 'p1', name: 'Bangladesh Foundation', approvedForNewProjects: true })
    const store = usePartnerStore()
    await store.fetchOne('p1')
    getMock.mockClear()

    putMock.mockRejectedValue(new Error('boom'))
    const res = await store.setApproval('p1', false)

    // Unlike changeStatus, nothing is stale — so no resync.
    expect(getMock).not.toHaveBeenCalled()
    expect(store.current?.approvedForNewProjects).toBe(true)
    expect(res.isSuccess).toBe(false)
    expect(store.error).toBeTruthy()
  })
})

function profilePayload(): UpdatePartnerProfilePayload {
  return {
    name: 'Crescent Relief Foundation',
    partnerTypeId: '477187bd-1e44-4f19-9fe7-f3d39b66e0d9',
    email: 'contact@crescent.org',
    phone: '+254700000000',
    website: null,
    addressLine1: '12 Moi Ave',
    addressLine2: null,
    addressCityId: 'ci-1',
    addressState: null,
    addressPostalCode: null,
    addressCountryId: '714c4732-da7e-47d3-9014-727c7769733b',
    countryIds: ['714c4732-da7e-47d3-9014-727c7769733b'],
    servedProgramAreaIds: ['d35ecda4-8e8f-4085-89be-47dfd0688c9f'],
    tagIds: [],
    bankAccounts: [],
  }
}

describe('usePartnerStore.updateProfile', () => {
  it('sends the payload to the profile route and adopts the returned partner', async () => {
    putMock.mockResolvedValue({ id: 'p1', name: 'Crescent Relief Foundation' })
    const store = usePartnerStore()

    const res = await store.updateProfile('p1', profilePayload())

    expect(putMock).toHaveBeenCalledWith('/api/partners/p1', profilePayload())
    expect(store.current?.name).toBe('Crescent Relief Foundation')
    expect(res.isSuccess).toBe(true)
  })

  it('carries no compliance field and no status', async () => {
    // Guards the sharpest mistake available here: reusing the create payload
    // would send `status: 'Draft'` and demote a live partner, and would push
    // compliance fields at an endpoint that does not own them.
    putMock.mockResolvedValue({ id: 'p1' })
    const store = usePartnerStore()

    await store.updateProfile('p1', profilePayload())

    const body = putMock.mock.calls.at(-1)![1] as Record<string, unknown>
    for (const forbidden of [
      'status',
      'riskLevel',
      'dueDiligenceStatus',
      'recommendationSummary',
      'redFlagIds',
      'programAreaJudgements',
    ]) {
      expect(body).not.toHaveProperty(forbidden)
    }
  })

  it('leaves the loaded partner untouched and does not refetch on failure', async () => {
    // Unlike changeStatus, a refetch here would overwrite edits the user has
    // not saved yet.
    getMock.mockResolvedValue({ id: 'p1', name: 'Before' })
    const store = usePartnerStore()
    await store.fetchOne('p1')
    getMock.mockClear()

    putMock.mockRejectedValue(new Error('boom'))
    const res = await store.updateProfile('p1', profilePayload())

    expect(getMock).not.toHaveBeenCalled()
    expect(store.current?.name).toBe('Before')
    expect(res.isSuccess).toBe(false)
    expect(store.error).toBeTruthy()
  })
})

describe('usePartnerStore.updateCompliance', () => {
  const compliance = (): UpdateCompliancePayload => ({
    dueDiligenceStatus: 'Approved',
    recommendationSummary: 'Approved with periodic review.',
    redFlagIds: ['f52d3b65-2308-48ac-9f20-c4d8c26f9639'],
    programAreaJudgements: [
      { programAreaId: 'd35ecda4-8e8f-4085-89be-47dfd0688c9f', role: 'CautionFor' },
    ],
  })

  it('sends the payload to the compliance route and adopts the returned partner', async () => {
    putMock.mockResolvedValue({ id: 'p1', riskLevel: { id: 'Medium', name: 'Medium' } })
    const store = usePartnerStore()

    const res = await store.updateCompliance('p1', compliance())

    expect(putMock).toHaveBeenCalledWith('/api/partners/p1/compliance', compliance())
    expect(res.isSuccess).toBe(true)
  })

  it('carries no profile field', async () => {
    // The two writes are disjoint; a field in both would mean one save silently
    // overwriting the other's slice.
    putMock.mockResolvedValue({ id: 'p1' })
    const store = usePartnerStore()

    await store.updateCompliance('p1', compliance())

    const body = putMock.mock.calls.at(-1)![1] as Record<string, unknown>
    for (const forbidden of ['name', 'email', 'countryIds', 'servedProgramAreaIds', 'bankAccounts']) {
      expect(body).not.toHaveProperty(forbidden)
    }
  })

  it('leaves the loaded partner untouched and does not refetch on failure', async () => {
    getMock.mockResolvedValue({ id: 'p1', name: 'Before' })
    const store = usePartnerStore()
    await store.fetchOne('p1')
    getMock.mockClear()

    putMock.mockRejectedValue(new Error('boom'))
    const res = await store.updateCompliance('p1', compliance())

    expect(getMock).not.toHaveBeenCalled()
    expect(store.current?.name).toBe('Before')
    expect(res.isSuccess).toBe(false)
  })
})

describe('usePartnerStore loading vs saving', () => {
  const compliance = (): UpdateCompliancePayload => ({
    dueDiligenceStatus: 'Approved',
    recommendationSummary: null,
    redFlagIds: [],
    programAreaJudgements: [],
  })

  it('raises `loading` while it reads, and never `saving`', async () => {
    let release: (v: unknown) => void = () => {}
    getMock.mockReturnValue(new Promise((r) => { release = r }))
    const store = usePartnerStore()

    const pending = store.fetchOne('p1')

    expect(store.loading).toBe(true)
    expect(store.saving).toBe(false)

    release({ id: 'p1', name: 'Bangladesh Foundation' })
    await pending
    expect(store.loading).toBe(false)
  })

  it('raises `saving` while it writes, and never `loading`', async () => {
    let release: (v: unknown) => void = () => {}
    putMock.mockReturnValue(new Promise((r) => { release = r }))
    const store = usePartnerStore()

    const pending = store.updateCompliance('p1', compliance())

    // THE SEPARATION THIS SPLIT EXISTS FOR. A screen gated on `loading` asks
    // "is there a partner yet" — the detail page's spinner, which used to
    // replace the tab strip mid-write, and the edit page's, which used to
    // replace the form the user was saving.
    expect(store.saving).toBe(true)
    expect(store.loading).toBe(false)

    release({ id: 'p1' })
    await pending
    expect(store.saving).toBe(false)
  })

  it('does not let one write clear another write\'s flag', async () => {
    // The flag is shared across the writes on purpose — the surfaces that write
    // are mutually exclusive on screen — so what has to hold is that it stays
    // raised until the LAST of them settles, rather than being cleared by
    // whichever finishes first.
    let releaseApproval: (v: unknown) => void = () => {}
    putMock.mockReturnValueOnce(new Promise((r) => { releaseApproval = r }))
    const store = usePartnerStore()
    const approval = store.setApproval('p1', true)

    putMock.mockResolvedValue({ id: 'p1' })
    await store.updateCompliance('p1', compliance())

    expect(store.saving).toBe(true)

    releaseApproval({ id: 'p1', approvedForNewProjects: true })
    await approval
    expect(store.saving).toBe(false)
  })
})

describe('usePartnerStore.setTags', () => {
  const TAG = { id: 'a1d6c0f2-6f2e-4a4b-9d43-6a9b9a0e7c11', name: 'Donor' }

  it('PUTs only the tag ids to the tags endpoint and adopts the returned partner', async () => {
  const ID = '9b1b7b8e-1c62-4c55-9a43-0f1a3c1f2e11'
    const returned = { ...{ id: ID, name: 'Acme Relief', tags: [TAG] }, tags: [TAG] }
    putMock.mockResolvedValue(returned)
    const store = usePartnerStore()

    const res = await store.setTags(ID, [TAG.id])

    expect(putMock).toHaveBeenCalledWith(`/api/partners/${ID}/tags`, { tagIds: [TAG.id] })
    expect(res.isSuccess).toBe(true)
    expect(store.current?.tags).toEqual([TAG])
  })

  it('leaves the read flag alone, so the page does not drop to its spinner', async () => {
  const ID = '9b1b7b8e-1c62-4c55-9a43-0f1a3c1f2e11'
    let seen: boolean | undefined
    const store = usePartnerStore()
    putMock.mockImplementation(async () => {
      seen = store.loading
      return { ...{ id: ID, name: 'Acme Relief', tags: [TAG] }, tags: [] }
    })

    await store.setTags(ID, [])

    expect(seen).toBe(false)
  })

  it('reports the failure without touching the partner', async () => {
  const ID = '9b1b7b8e-1c62-4c55-9a43-0f1a3c1f2e11'
    putMock.mockRejectedValue(new Error('A retired tag cannot be newly assigned.'))
    const store = usePartnerStore()

    const res = await store.setTags(ID, [TAG.id])

    expect(res.isSuccess).toBe(false)
    expect(res.isSuccess ? undefined : res.error).toBe('A retired tag cannot be newly assigned.')
    expect(store.current).toBeNull()
  })
})
