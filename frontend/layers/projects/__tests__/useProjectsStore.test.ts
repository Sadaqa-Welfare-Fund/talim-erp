import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { useProjectsStore } from '~~/layers/projects/stores/useProjectsStore'

const ROUTE = '/api/projects'
const PARTNER = '0bcba98e-628f-4614-88e2-98e4aa0a302d'

function page(overrides: Record<string, unknown> = {}) {
  return {
    items: [{ id: 'p1', code: '2026-RAM-YEM-01', title: 'Abrigo de Inverno' }],
    page: 1,
    pageSize: 5,
    totalCount: 1,
    totalPages: 1,
    ...overrides,
  }
}

function lastParams() {
  return getMock.mock.calls.at(-1)![1] as Record<string, unknown>
}

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  // The store treats the response as authoritative about which page it got, so
  // the mock echoes the requested paging back rather than always claiming page 1
  // — no real paginated endpoint behaves the latter way.
  getMock.mockImplementation((_route: string, params: { pageNumber: number, pageSize: number }) =>
    Promise.resolve(page({ page: params.pageNumber, pageSize: params.pageSize })),
  )
})

describe('useProjectsStore.loadFor', () => {
  it('sends partnerIds as an array from the first page with no status', async () => {
    const store = useProjectsStore()
    await store.loadFor(PARTNER)

    expect(getMock).toHaveBeenCalledWith(ROUTE, {
      partnerIds: [PARTNER],
      pageNumber: 1,
      pageSize: 5,
    })
    // An array, not a comma-joined string — ofetch turns this into repeat-key
    // form, which is the only shape the endpoint binds.
    expect(lastParams().partnerIds).toEqual([PARTNER])
    expect(lastParams()).not.toHaveProperty('status')
    expect(store.items).toHaveLength(1)
  })

  it('replaces the previous partner’s projects rather than stacking them', async () => {
    const store = useProjectsStore()
    getMock.mockResolvedValueOnce(page({ items: [{ id: 'a' }, { id: 'b' }], totalCount: 2 }))
    await store.loadFor(PARTNER)
    expect(store.items).toHaveLength(2)

    getMock.mockResolvedValueOnce(page({ items: [{ id: 'z' }], totalCount: 1 }))
    await store.loadFor('other-partner')

    expect(store.items).toEqual([{ id: 'z' }])
  })

  it('opens with no status restriction, so nothing is hidden before the user asks', async () => {
    const store = useProjectsStore()
    await store.loadFor(PARTNER)

    // Guards the tab's resting state: "All statuses". A default status added to
    // the query later would hide projects the user never chose to hide.
    expect(store.query.status).toBeUndefined()
    expect(store.hasStatusFilter).toBe(false)
    expect(lastParams()).not.toHaveProperty('status')
  })

  it('drops a status filter left over from a previous load', async () => {
    const store = useProjectsStore()
    await store.loadFor(PARTNER)
    await store.setStatusFilter('InProgress')

    await store.loadFor(PARTNER)

    expect(lastParams()).not.toHaveProperty('status')
    expect(store.hasStatusFilter).toBe(false)
  })
})

describe('useProjectsStore.loadAll', () => {
  it('omits the partner filter entirely rather than sending it empty', async () => {
    const store = useProjectsStore()
    await store.loadAll()

    expect(getMock).toHaveBeenCalledWith(ROUTE, { pageNumber: 1, pageSize: 5 })
    expect(lastParams()).not.toHaveProperty('partnerIds')
  })
})

describe('useProjectsStore.setStatusFilter', () => {
  it('sends the enum name as the status', async () => {
    const store = useProjectsStore()
    await store.loadFor(PARTNER)

    await store.setStatusFilter('InProgress')

    expect(lastParams()).toMatchObject({ status: 'InProgress' })
    expect(store.hasStatusFilter).toBe(true)
  })

  it('omits the param entirely when the filter is cleared', async () => {
    const store = useProjectsStore()
    await store.loadFor(PARTNER)
    await store.setStatusFilter('Draft')

    await store.setStatusFilter(undefined)

    // The endpoint 400s on an unparseable status rather than ignoring it, so an
    // empty value must never reach it.
    expect(lastParams()).not.toHaveProperty('status')
    expect(store.hasStatusFilter).toBe(false)
  })

  it('returns to the first page when the filter changes from a later page', async () => {
    const store = useProjectsStore()
    await store.loadFor(PARTNER)
    await store.setPage({ page: 2 })
    expect(store.query.pageNumber).toBe(3)

    await store.setStatusFilter('Completed')

    // The stale page number must never reach the server — it addresses rows that
    // do not exist in the new result set.
    expect(lastParams()).toMatchObject({ pageNumber: 1, status: 'Completed' })
  })
})

describe('useProjectsStore.setPage', () => {
  it('translates the zero-based paginator page to the one-based API page', async () => {
    const store = useProjectsStore()
    await store.loadFor(PARTNER)

    await store.setPage({ page: 2 })

    expect(lastParams()).toMatchObject({ pageNumber: 3, pageSize: 5 })
  })

  it('preserves the status filter across a page change', async () => {
    const store = useProjectsStore()
    await store.loadFor(PARTNER)
    await store.setStatusFilter('Planned')

    await store.setPage({ page: 1 })

    expect(lastParams()).toMatchObject({
      status: 'Planned',
      partnerIds: [PARTNER],
      pageNumber: 2,
    })
  })
})

describe('useProjectsStore failure handling', () => {
  it('keeps the projects already shown when a page change fails', async () => {
    const store = useProjectsStore()
    getMock.mockResolvedValueOnce(page({ items: [{ id: 'a' }, { id: 'b' }], totalCount: 30 }))
    await store.loadFor(PARTNER)

    getMock.mockRejectedValueOnce(new Error('boom'))
    await expect(store.setPage({ page: 1 })).resolves.toBeUndefined()

    expect(store.items).toHaveLength(2)
    expect(store.loading).toBe(false)
  })
})
