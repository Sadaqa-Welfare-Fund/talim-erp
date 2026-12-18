import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { createPinia, setActivePinia } from 'pinia'

const getMock = vi.hoisted(() => vi.fn())
const postMock = vi.hoisted(() => vi.fn())
const putMock = vi.hoisted(() => vi.fn())
mockNuxtImport('useApi', () => () => ({ get: getMock, post: postMock, put: putMock }))

import { useCatalogueAdminStore } from '~~/layers/catalogues/stores/useCatalogueAdminStore'
import { useCataloguesStore } from '~~/layers/shared/composables/useCataloguesStore'

function row(overrides: Record<string, unknown> = {}) {
  return {
    id: 'r1',
    name: 'Kenya',
    isActive: true,
    createdOnUtc: '2026-01-01T00:00:00Z',
    createdBy: null,
    lastModifiedOnUtc: null,
    lastModifiedBy: null,
    ...overrides,
  }
}
const lastUrl = (m: typeof getMock) => m.mock.calls.at(-1)![0] as string
const lastBody = (m: typeof postMock) => m.mock.calls.at(-1)![1]

beforeEach(() => {
  setActivePinia(createPinia())
  getMock.mockReset(); postMock.mockReset(); putMock.mockReset()
  getMock.mockResolvedValue([])
  postMock.mockResolvedValue(undefined)
  putMock.mockResolvedValue(undefined)
})

describe('useCatalogueAdminStore routing', () => {
  it('calls the ADMIN spelling, not the directory key', async () => {
    const store = useCatalogueAdminStore()
    await store.loadFor('redFlag')

    // `redFlag` → `red-flags`. A derivation would produce `redFlags` and 404
    // under a name that looks right.
    expect(lastUrl(getMock)).toBe('/api/srm/catalogues/red-flags')
  })

  it('never sends activeOnly — retired rows are why this screen exists', async () => {
    const store = useCatalogueAdminStore()
    await store.loadFor('tag')

    expect(lastUrl(getMock)).toBe('/api/srm/catalogues/tags')
    // No params argument at all: hiding retired rows is a client-side toggle.
    expect(getMock.mock.calls.at(-1)!.length).toBe(1)
  })

  it('ignores a key with no admin route', async () => {
    const store = useCatalogueAdminStore()
    await store.loadFor('taskStatus')

    // SmartEnums have no admin endpoint; asking for one would 404.
    expect(getMock).not.toHaveBeenCalled()
  })

  it('clears rows on switch so a previous catalogue cannot linger', async () => {
    const store = useCatalogueAdminStore()
    getMock.mockResolvedValueOnce([row({ name: 'Kenya' })])
    await store.loadFor('country')
    expect(store.rows).toHaveLength(1)

    getMock.mockResolvedValueOnce([])
    await store.loadFor('tag')
    expect(store.rows).toHaveLength(0)
  })

  it('discards a superseded response', async () => {
    const store = useCatalogueAdminStore()

    let release: (v: unknown) => void = () => {}
    getMock.mockReturnValueOnce(new Promise((r) => { release = r }))
    getMock.mockResolvedValueOnce([row({ id: 'fast', name: 'Tag' })])

    const slow = store.loadFor('country')
    await store.loadFor('tag')
    release([row({ id: 'slow', name: 'Kenya' })])
    await slow

    // Otherwise the rail says "Tags" while the table shows countries.
    expect(store.rows.map((r) => r.id)).toEqual(['fast'])
    expect(store.loading).toBe(false)
  })
})

describe('useCatalogueAdminStore writes', () => {
  it('posts an ARRAY, because the endpoint takes one', async () => {
    const store = useCatalogueAdminStore()
    await store.loadFor('tag')

    await store.create([{ name: 'urgent' }])

    expect(lastUrl(postMock)).toBe('/api/srm/catalogues/tags')
    expect(lastBody(postMock)).toEqual([{ name: 'urgent' }])
  })

  it('retires by sending EVERY field with isActive flipped', async () => {
    const store = useCatalogueAdminStore()
    await store.loadFor('country')

    await store.setActive(row({ name: 'Sudan', code: 'SDN' }) as never, false)

    // `PUT` replaces all editable fields — sending only `isActive` would clear
    // the name and the code.
    expect(lastBody(putMock)).toEqual({ name: 'Sudan', code: 'SDN', isActive: false })
  })

  it('restores the same way', async () => {
    const store = useCatalogueAdminStore()
    await store.loadFor('tag')

    await store.setActive(row({ name: 'urgent', isActive: false }) as never, true)

    expect(lastBody(putMock)).toMatchObject({ name: 'urgent', isActive: true })
  })

  it('reloads the same catalogue after a write', async () => {
    const store = useCatalogueAdminStore()
    await store.loadFor('tag')

    await store.create([{ name: 'x' }])

    expect(lastUrl(getMock)).toBe('/api/srm/catalogues/tags')
  })

  it('does not reload when a write fails', async () => {
    const store = useCatalogueAdminStore()
    await store.loadFor('tag')
    const before = getMock.mock.calls.length

    postMock.mockRejectedValue(new Error('boom'))
    const res = await store.create([{ name: 'x' }])

    expect(res).toMatchObject({ isSuccess: false })
    expect(getMock.mock.calls.length).toBe(before)
    expect(store.saving).toBe(false)
  })

  it('refuses to write with no catalogue selected', async () => {
    const store = useCatalogueAdminStore()
    const res = await store.create([{ name: 'x' }])

    expect(res).toMatchObject({ isSuccess: false })
    expect(postMock).not.toHaveBeenCalled()
  })
})

describe('useCatalogueAdminStore directory invalidation', () => {
  it('drops the edited catalogue from the cache the rest of the app reads', async () => {
    const directory = useCataloguesStore()
    directory.map.tag = [{ id: 't1', name: 'urgent', code: null }]
    directory.map.country = [{ id: 'c1', name: 'Kenya', code: 'KEN' }]

    const store = useCatalogueAdminStore()
    await store.loadFor('tag')
    await store.create([{ name: 'legal' }])

    // THE behaviour this store exists for. Without it, a retired row keeps
    // appearing in every `<select>` until the page is reloaded — silent, and
    // indistinguishable from a backend fault.
    expect(directory.map.tag).toBeUndefined()
    // And only that one: dropping everything would refetch twenty catalogues
    // because one tag was renamed.
    expect(directory.map.country).toHaveLength(1)
  })

  it('invalidates on retire as well as on add', async () => {
    const directory = useCataloguesStore()
    directory.map.country = [{ id: 'c1', name: 'Sudan', code: 'SDN' }]

    const store = useCatalogueAdminStore()
    await store.loadFor('country')
    await store.setActive(row({ name: 'Sudan', code: 'SDN' }) as never, false)

    expect(directory.map.country).toBeUndefined()
  })
})

/**
 * The endpoint answers `201` with NO BODY and silently skips names that already
 * exist, so what happened can only be established by comparing the rows before
 * the write with the rows after the reload. Counting the draft would claim
 * insertions the server never made — which is what these guard.
 */
describe('useCatalogueAdminStore bulk add', () => {
  /** First `get` is the initial load, second is the post-write reload. */
  function loadThenReload(before: unknown[], after: unknown[]) {
    getMock.mockResolvedValueOnce(before).mockResolvedValueOnce(after)
  }

  it('sends every row in ONE request, as a top-level array', async () => {
    loadThenReload([], [row({ id: 'a', name: 'Alpha' }), row({ id: 'b', name: 'Beta' })])

    const store = useCatalogueAdminStore()
    await store.loadFor('tag')
    await store.create([{ name: 'Alpha' }, { name: 'Beta' }])

    expect(postMock).toHaveBeenCalledTimes(1)
    expect(lastBody(postMock)).toEqual([{ name: 'Alpha' }, { name: 'Beta' }])
  })

  it('reports what the server did, not what was sent', async () => {
    // "urgent" is already there; the other two are new.
    loadThenReload(
      [row({ id: 'u', name: 'urgent' })],
      [row({ id: 'u', name: 'urgent' }), row({ id: 'l', name: 'legal' }), row({ id: 'f', name: 'finance' })],
    )

    const store = useCatalogueAdminStore()
    await store.loadFor('tag')
    const res = await store.create([{ name: 'urgent' }, { name: 'legal' }, { name: 'finance' }])

    expect(res).toMatchObject({ isSuccess: true })
    expect(res.isSuccess && res.data).toEqual({
      created: ['legal', 'finance'],
      skipped: ['urgent'],
    })
  })

  it('reports nothing created when every row already existed', async () => {
    const existing = [row({ id: 'u', name: 'urgent' })]
    loadThenReload(existing, existing)

    const store = useCatalogueAdminStore()
    await store.loadFor('tag')
    const res = await store.create([{ name: 'urgent' }])

    expect(res.isSuccess && res.data).toEqual({ created: [], skipped: ['urgent'] })
  })

  it('matches case-insensitively, as the server does', async () => {
    const existing = [row({ id: 'u', name: 'Urgent' })]
    loadThenReload(existing, existing)

    const store = useCatalogueAdminStore()
    await store.loadFor('tag')
    const res = await store.create([{ name: 'urgent' }])

    expect(res.isSuccess && res.data).toEqual({ created: [], skipped: ['urgent'] })
  })

  /**
   * The one catalogue where keying the comparison on the name would be wrong:
   * currencies carry no unique index on it, so a second "Dollar" under another
   * code is a real insertion that a name-keyed diff would report as skipped.
   */
  it('keys currencies on the CODE, so a repeated name still counts as created', async () => {
    loadThenReload(
      [row({ id: 'usd', name: 'Dollar', code: 'USD' })],
      [row({ id: 'usd', name: 'Dollar', code: 'USD' }), row({ id: 'aud', name: 'Dollar', code: 'AUD' })],
    )

    const store = useCatalogueAdminStore()
    await store.loadFor('currency')
    const res = await store.create([{ name: 'Dollar', code: 'AUD' }])

    expect(res.isSuccess && res.data).toEqual({ created: ['Dollar'], skipped: [] })
  })

  it('refuses an empty list without calling the endpoint', async () => {
    const store = useCatalogueAdminStore()
    await store.loadFor('tag')
    const res = await store.create([])

    expect(res).toMatchObject({ isSuccess: false })
    expect(postMock).not.toHaveBeenCalled()
  })
})
