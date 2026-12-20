// @vitest-environment nuxt
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'

import { useIdentityAdmin } from '~~/layers/identity/composables/useIdentityAdmin'

/**
 * The lifecycle calls hit the LOCAL id and answer every failure themselves
 * (`silent`), with a soft 403 so an admin who can still read the page is not
 * sent to /no-access.
 */
const post = vi.hoisted(() => vi.fn())
const del = vi.hoisted(() => vi.fn())

mockNuxtImport('useAuth', () => () => ({ user: { value: null }, logout: async () => {} }))
mockNuxtImport('useApi', () => () => ({ get: vi.fn(), post, put: vi.fn(), del }))

const OWN_FAILURES = { forbidden: 'soft', silent: true }

beforeEach(() => {
  post.mockReset().mockResolvedValue(undefined)
  del.mockReset().mockResolvedValue(undefined)
})

describe('useIdentityAdmin lifecycle calls', () => {
  it('deactivates by local id', async () => {
    await useIdentityAdmin().deactivateUser('L1')
    expect(post).toHaveBeenCalledWith('/api/identity/users/L1/deactivate', {}, OWN_FAILURES)
  })

  it('reactivates by local id', async () => {
    await useIdentityAdmin().reactivateUser('L1')
    expect(post).toHaveBeenCalledWith('/api/identity/users/L1/reactivate', {}, OWN_FAILURES)
  })

  it('deletes by local id', async () => {
    await useIdentityAdmin().deleteUser('L1')
    expect(del).toHaveBeenCalledWith('/api/identity/users/L1', OWN_FAILURES)
  })
})
