import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock }))

import { useContactsStore } from '~~/layers/contacts/stores/useContactsStore'

const ROUTE = '/api/contacts'
const PARTNER = '0bcba98e-628f-4614-88e2-98e4aa0a302d'

function page(overrides: Record<string, unknown> = {}) {
  return {
    items: [{ id: 'c1', name: 'Amina Yusuf', isActive: true, partner: { id: PARTNER, name: 'Bangladesh Foundation' } }],
    page: 1,
    pageSize: 5,
    totalCount: 1,
    totalPages: 1,
    ...overrides,
  }
}

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset()
  // The store treats the response as authoritative about which page it actually
  // got, so the default mock echoes the requested paging back rather than
  // always claiming page 1 — a fixed `page: 1` would be a server no real
  // paginated endpoint behaves like.
  getMock.mockImplementation((_route: string, params: { pageNumber: number, pageSize: number }) =>
    Promise.resolve(page({ page: params.pageNumber, pageSize: 5 })),
  )
})

describe('useContactsStore.loadFor', () => {
  it('requests the first page of a partner’s active contacts', async () => {
    const store = useContactsStore()
    await store.loadFor(PARTNER)

    expect(getMock).toHaveBeenCalledWith(ROUTE, {
      partnerId: PARTNER,
      isActive: true,
      pageNumber: 1,
      pageSize: 5,
    })
    expect(store.items).toHaveLength(1)
    expect(store.totalCount).toBe(1)
  })

  it('replaces the previous partner’s contacts rather than stacking them', async () => {
    const store = useContactsStore()
    getMock.mockResolvedValueOnce(page({ items: [{ id: 'a' }, { id: 'b' }], totalCount: 2 }))
    await store.loadFor(PARTNER)
    expect(store.items).toHaveLength(2)

    getMock.mockResolvedValueOnce(page({ items: [{ id: 'z' }], totalCount: 1 }))
    await store.loadFor('other-partner')

    expect(store.items).toEqual([{ id: 'z' }])
  })

  it('resets to the first page when reopened from a later page', async () => {
    const store = useContactsStore()
    await store.loadFor(PARTNER)
    await store.setPage({ page: 2 })
    expect(store.query.pageNumber).toBe(3)

    getMock.mockResolvedValue(page())
    await store.loadFor(PARTNER)

    expect(getMock).toHaveBeenLastCalledWith(ROUTE, expect.objectContaining({ pageNumber: 1 }))
  })
})

describe('useContactsStore.loadAll', () => {
  it('omits the partner filter entirely rather than sending it empty', async () => {
    const store = useContactsStore()
    await store.loadAll()

    expect(getMock).toHaveBeenCalledWith(ROUTE, {
      isActive: true,
      pageNumber: 1,
      pageSize: 5,
    })
    expect(getMock.mock.calls[0]![1]).not.toHaveProperty('partnerId')
  })
})

describe('useContactsStore.setActiveFilter', () => {
  it('omits isActive when including inactive contacts', async () => {
    const store = useContactsStore()
    await store.loadFor(PARTNER)

    await store.setActiveFilter(true)

    const params = getMock.mock.calls.at(-1)![1]
    expect(params).not.toHaveProperty('isActive')
    expect(store.includesInactive).toBe(true)
  })

  it('restores isActive=true when excluding inactive contacts again', async () => {
    const store = useContactsStore()
    await store.loadFor(PARTNER)
    await store.setActiveFilter(true)

    await store.setActiveFilter(false)

    expect(getMock).toHaveBeenLastCalledWith(ROUTE, expect.objectContaining({ isActive: true }))
    expect(store.includesInactive).toBe(false)
  })

  it('returns to the first page when the filter changes from a later page', async () => {
    const store = useContactsStore()
    getMock.mockResolvedValue(page({ page: 3, totalCount: 40, totalPages: 4 }))
    await store.loadFor(PARTNER)
    await store.setPage({ page: 2 })
    expect(store.query.pageNumber).toBe(3)

    await store.setActiveFilter(true)

    // The stale page number must never reach the server — it addresses rows
    // that do not exist in the new result set.
    expect(getMock).toHaveBeenLastCalledWith(ROUTE, expect.objectContaining({ pageNumber: 1 }))
  })
})

describe('useContactsStore.setPage', () => {
  it('translates the zero-based paginator page to the one-based API page', async () => {
    const store = useContactsStore()
    await store.loadFor(PARTNER)

    await store.setPage({ page: 2 })

    expect(getMock).toHaveBeenLastCalledWith(ROUTE, expect.objectContaining({
      pageNumber: 3,
      pageSize: 5,
    }))
  })

  it('never varies the page size — there is no control that could', async () => {
    const store = useContactsStore()
    await store.loadFor(PARTNER)

    await store.setPage({ page: 3 })

    expect(getMock.mock.calls.every((c) => (c[1] as { pageSize: number }).pageSize === 5)).toBe(true)
  })

  it('preserves the active filter across a page change', async () => {
    const store = useContactsStore()
    await store.loadFor(PARTNER)
    await store.setActiveFilter(true)

    await store.setPage({ page: 1 })

    const params = getMock.mock.calls.at(-1)![1]
    expect(params).not.toHaveProperty('isActive')
    expect(params).toMatchObject({ partnerId: PARTNER, pageNumber: 2 })
  })
})

describe('useContactsStore failure handling', () => {
  it('keeps the contacts already shown when a page change fails', async () => {
    const store = useContactsStore()
    getMock.mockResolvedValueOnce(page({ items: [{ id: 'a' }, { id: 'b' }], totalCount: 30 }))
    await store.loadFor(PARTNER)

    getMock.mockRejectedValueOnce(new Error('boom'))
    await expect(store.setPage({ page: 1 })).resolves.toBeUndefined()

    expect(store.items).toHaveLength(2)
    expect(store.loading).toBe(false)
  })
})
