import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
const putMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, post: postMock, put: putMock }))

import { useAssessmentCriteriaStore } from '~~/layers/catalogues/stores/useAssessmentCriteriaStore'

const LIST = '/api/srm/catalogues/assessment-criteria'
const NGO = 'type-ngo'
const AGENCY = 'type-agency'

function criterion(overrides: Record<string, unknown> = {}) {
  return {
    id: 'c1',
    partnerTypeId: NGO,
    name: 'Communication',
    isActive: true,
    createdOnUtc: '2026-01-01T00:00:00Z',
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    ...overrides,
  }
}

const lastUrl = (m: typeof getMock) => m.mock.calls.at(-1)![0] as string
const lastArgs = (m: typeof getMock) => m.mock.calls.at(-1)!

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset(); postMock.mockReset(); putMock.mockReset()
  getMock.mockResolvedValue([])
  postMock.mockResolvedValue(undefined)
  putMock.mockResolvedValue(undefined)
})

describe('useAssessmentCriteriaStore.load', () => {
  it('requests every criterion with NO query parameters', async () => {
    const store = useAssessmentCriteriaStore()

    await store.load()

    // Neither `partnerTypeId` nor `activeOnly`: the accordion draws every type,
    // and the retired rows are the reason an admin route exists at all.
    expect(lastArgs(getMock)).toEqual([LIST])
  })

  it('keeps retired criteria in the list', async () => {
    getMock.mockResolvedValue([
      criterion({ id: 'c1', name: 'Communication' }),
      criterion({ id: 'c2', name: 'Distribution', isActive: false }),
    ])
    const store = useAssessmentCriteriaStore()

    await store.load()

    expect(store.rows).toHaveLength(2)
    expect(store.rows.some((r) => !r.isActive)).toBe(true)
  })
})

describe('useAssessmentCriteriaStore.create', () => {
  it('posts a bare array to the NESTED route, with no partnerTypeId in the body', async () => {
    const store = useAssessmentCriteriaStore()

    await store.create(NGO, [{ name: 'Governance' }])

    const [url, body] = postMock.mock.calls.at(-1)!
    expect(url).toBe(`/api/srm/catalogues/partner-types/${NGO}/assessment-criteria`)
    // The parent belongs in the path. Sending it in the body as well would give
    // the server two answers to choose between.
    expect(body).toEqual([{ name: 'Governance' }])
  })

  it('reports a name that already exists UNDER THE SAME type as skipped', async () => {
    getMock.mockResolvedValue([criterion({ name: 'Communication' })])
    const store = useAssessmentCriteriaStore()
    await store.load()

    const res = await store.create(NGO, [{ name: 'Communication' }])

    expect(res.isSuccess).toBe(true)
    expect(res.isSuccess && res.data).toEqual({ created: [], skipped: ['Communication'] })
  })

  it('reports a name that exists under ANOTHER type as created', async () => {
    // NGO already has "Communication"; the same name is added under Agency.
    getMock.mockResolvedValueOnce([criterion({ id: 'c1', partnerTypeId: NGO })])
    const store = useAssessmentCriteriaStore()
    await store.load()

    // After the write the server holds both — two independent rows.
    getMock.mockResolvedValueOnce([
      criterion({ id: 'c1', partnerTypeId: NGO }),
      criterion({ id: 'c2', partnerTypeId: AGENCY }),
    ])
    const res = await store.create(AGENCY, [{ name: 'Communication' }])

    // THE REGRESSION TEST FOR AN UNSCOPED IDENTITY. Keyed by name alone, the
    // name would be found in `before` and reported as skipped, telling the
    // administrator nothing happened while the server had created a row.
    expect(res.isSuccess && res.data).toEqual({ created: ['Communication'], skipped: [] })
  })

  it('refuses an empty payload without calling the endpoint', async () => {
    const store = useAssessmentCriteriaStore()

    const res = await store.create(NGO, [])

    expect(res.isSuccess).toBe(false)
    expect(postMock).not.toHaveBeenCalled()
  })
})

describe('useAssessmentCriteriaStore.update', () => {
  it('puts to the FLAT route, addressing the row rather than its parent', async () => {
    const store = useAssessmentCriteriaStore()

    await store.update('c1', { name: 'Communication and transparency', isActive: true })

    const [url, body] = putMock.mock.calls.at(-1)!
    expect(url).toBe(`${LIST}/c1`)
    expect(body).toEqual({ name: 'Communication and transparency', isActive: true })
  })

  it('carries the current name when retiring, since PUT replaces every field', async () => {
    const store = useAssessmentCriteriaStore()

    await store.setActive(criterion({ name: 'Distribution' }) as never, false)

    // Sending `isActive` alone would clear the name — the endpoint is a full
    // replacement, not a patch.
    expect(putMock.mock.calls.at(-1)![1]).toEqual({ name: 'Distribution', isActive: false })
  })

  it('reloads after a write so the accordion reflects the server', async () => {
    const store = useAssessmentCriteriaStore()
    getMock.mockClear()

    await store.update('c1', { name: 'Renamed', isActive: true })

    expect(lastUrl(getMock)).toBe(LIST)
  })
})

describe('useAssessmentCriteriaStore.forType', () => {
  it('returns only the criteria of one partner type', async () => {
    getMock.mockResolvedValue([
      criterion({ id: 'c1', partnerTypeId: NGO, name: 'Communication' }),
      criterion({ id: 'c2', partnerTypeId: AGENCY, name: 'Communication' }),
      criterion({ id: 'c3', partnerTypeId: NGO, name: 'Distribution' }),
    ])
    const store = useAssessmentCriteriaStore()
    await store.load()

    // This is what scopes the dialog's duplicate check: it is handed one type's
    // rows, so a name used under another type is never refused.
    expect(store.forType(NGO).map((c) => c.name)).toEqual(['Communication', 'Distribution'])
    expect(store.forType(AGENCY)).toHaveLength(1)
  })
})
