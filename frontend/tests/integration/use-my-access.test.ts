import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'

const fetchMock = vi.hoisted(() => vi.fn())
const refreshMock = vi.hoisted(() => vi.fn())
const stateStore = vi.hoisted(() => new Map<string, { value: unknown }>())

// useRequestFetch() returns the request-aware fetch (forwards cookies on SSR).
mockNuxtImport('useRequestFetch', () => () => fetchMock)
mockNuxtImport('useAuth', () => () => ({ refreshSession: refreshMock }))
mockNuxtImport('useState', () => <T>(key: string, init: () => T) => {
  if (!stateStore.has(key)) stateStore.set(key, { value: init() })
  return stateStore.get(key) as { value: T }
})
mockNuxtImport('computed', () => (fn: () => unknown) => ({
  get value() {
    return fn()
  },
}))

import { useMyAccess } from '~~/layers/identity/composables/useMyAccess'

// The /me contract: a flat permission list plus assigned role keys. No module
// grouping, no super-admin flag — `platform-admin` just carries every key.
const grantResponse = {
  id: 'u1',
  externalId: 'kc-1',
  username: 'a.b',
  email: 'a@b.c',
  firstName: 'A',
  lastName: 'B',
  displayName: 'A B',
  isActive: true,
  roles: ['srm-user'],
  permissions: ['srm:partners.read', 'authz.read'],
}

describe('useMyAccess', () => {
  beforeEach(() => {
    fetchMock.mockReset()
    refreshMock.mockReset()
    stateStore.clear()
  })

  it('200 → caches grants; hasPermission / hasRole reflect them', async () => {
    fetchMock.mockResolvedValueOnce(grantResponse)
    const a = useMyAccess()
    await a.fetch()
    expect(a.hasPermission('srm:partners.read')).toBe(true)
    expect(a.hasPermission('SRM:PARTNERS.READ')).toBe(true) // case-insensitive
    expect(a.hasPermission('srm:projects.read')).toBe(false)
    expect(a.hasRole('srm-user')).toBe(true)
    expect(a.permissions.value).toEqual(grantResponse.permissions)
  })

  it('fetches at most once (cached in useState)', async () => {
    fetchMock.mockResolvedValueOnce(grantResponse)
    const a = useMyAccess()
    await a.fetch()
    await a.fetch()
    expect(fetchMock).toHaveBeenCalledOnce()
  })

  it('does not swallow a 403, because the endpoint cannot send one', async () => {
    fetchMock.mockRejectedValueOnce({ statusCode: 403 })
    const a = useMyAccess()

    // This used to be caught and answered with a fabricated empty response.
    // `/me` is the ONE endpoint with no policy, so a 403 is unreachable, and
    // the fabrication carried `isActive: false` while the contract reports an
    // unprovisioned caller as ACTIVE — which would have told somebody who was
    // never granted access that theirs had been revoked.
    //
    // An impossible status now behaves like any other failed read: nothing is
    // cached, nothing is invented, and the caller is told the read failed.
    await expect(a.fetch()).rejects.toBeTruthy()
    expect(a.loaded.value).toBe(false)
  })

  it('does not swallow a 404 either', async () => {
    fetchMock.mockRejectedValueOnce({ statusCode: 404 })
    const a = useMyAccess()

    // A caller with no mirrored user is a 200 carrying a null id. "Not
    // provisioned yet" is a state, not a missing record.
    await expect(a.fetch()).rejects.toBeTruthy()
    expect(a.loaded.value).toBe(false)
  })

  it('401 on client → refresh once + retry, then caches', async () => {
    fetchMock.mockRejectedValueOnce({ statusCode: 401 }).mockResolvedValueOnce(grantResponse)
    refreshMock.mockResolvedValueOnce(true)
    const a = useMyAccess()
    await a.fetch()
    expect(refreshMock).toHaveBeenCalledOnce()
    expect(fetchMock).toHaveBeenCalledTimes(2)
    expect(a.hasPermission('srm:partners.read')).toBe(true)
  })

  it('401 then refresh fails → rethrows (fail open), nothing cached', async () => {
    fetchMock.mockRejectedValueOnce({ statusCode: 401 })
    refreshMock.mockResolvedValueOnce(false)
    const a = useMyAccess()
    await expect(a.fetch()).rejects.toBeTruthy()
    expect(a.loaded.value).toBe(false)
  })

  it('5xx → fail-open: rethrows, nothing cached', async () => {
    fetchMock.mockRejectedValueOnce({ statusCode: 503 })
    const a = useMyAccess()
    await expect(a.fetch()).rejects.toBeTruthy()
    expect(a.loaded.value).toBe(false)
  })
})
