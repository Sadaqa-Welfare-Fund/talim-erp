import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'

const {
  navigateToMock,
  setPageLayoutMock,
  oidcState,
  handleAuthFailureMock,
  refreshSessionMock,
  accessState,
} = vi.hoisted(() => ({
  navigateToMock: vi.fn(),
  setPageLayoutMock: vi.fn(),
  oidcState: { loggedIn: { value: false }, currentProvider: { value: null as string | null } },
  handleAuthFailureMock: vi.fn(),
  refreshSessionMock: vi.fn(),
  // The flat model: a permission list. No module grouping, no super-admin flag.
  accessState: { permissions: [] as string[], fetchImpl: async () => {} },
}))

mockNuxtImport('navigateTo', () => navigateToMock)
mockNuxtImport('setPageLayout', () => setPageLayoutMock)
mockNuxtImport('useOidcAuth', () => () => oidcState)
mockNuxtImport('useAuth', () => () => ({
  handleAuthFailure: handleAuthFailureMock,
  refreshSession: refreshSessionMock,
}))
mockNuxtImport('useMyAccess', () => () => ({
  fetch: () => accessState.fetchImpl(),
  permissions: { value: accessState.permissions },
}))

import authMiddleware from '~~/layers/identity/middleware/auth.global'
const route = (p: string) => ({ path: p, fullPath: p }) as ReturnType<typeof useRoute>

describe('auth.global', () => {
  beforeEach(() => {
    navigateToMock.mockReset()
    setPageLayoutMock.mockReset()
    handleAuthFailureMock.mockReset()
    refreshSessionMock.mockReset()
    oidcState.loggedIn.value = false
    oidcState.currentProvider.value = null
    accessState.permissions = []
    accessState.fetchImpl = async () => {}
  })

  it('exempts /no-access and /auth/error', async () => {
    await authMiddleware(route('/no-access'), route('/'))
    await authMiddleware(route('/auth/error'), route('/'))
    expect(handleAuthFailureMock).not.toHaveBeenCalled()
  })

  it('unauthenticated (no provider) → handleAuthFailure(login, to.fullPath)', async () => {
    await authMiddleware(route('/partners'), route('/'))
    expect(handleAuthFailureMock).toHaveBeenCalledWith('login', '/partners')
  })

  it('logged-in with grants → allows (no redirect)', async () => {
    oidcState.loggedIn.value = true
    accessState.permissions = ['srm:partners.read', 'srm:projects.read']
    await authMiddleware(route('/'), route('/'))
    expect(navigateToMock).not.toHaveBeenCalled()
    expect(handleAuthFailureMock).not.toHaveBeenCalled()
  })

  it('logged-in, no permissions → /no-access under auth layout', async () => {
    oidcState.loggedIn.value = true
    accessState.permissions = []
    await authMiddleware(route('/'), route('/'))
    expect(setPageLayoutMock).toHaveBeenCalledWith('auth')
    expect(navigateToMock).toHaveBeenCalledWith('/no-access')
  })

  it('a single permission is enough to pass the gate', async () => {
    // There is no super-admin short-circuit in the flat model — `platform-admin`
    // simply carries every key, so it reaches this gate like anyone else.
    oidcState.loggedIn.value = true
    accessState.permissions = ['srm.access']
    await authMiddleware(route('/'), route('/'))
    expect(navigateToMock).not.toHaveBeenCalled()
  })

  it('sends a failed access read to the unavailable state, carrying the path', async () => {
    oidcState.loggedIn.value = true
    accessState.fetchImpl = async () => {
      throw new Error('5xx')
    }

    await authMiddleware(route('/partners'), route('/'))

    // This used to fail OPEN and return silently. Failing open sounds safe and
    // is not: permissions never loaded, so every control is hidden and every
    // request errors — the caller lands in an empty shell covered in red
    // toasts, saying nothing. The path rides along so a successful retry
    // resumes it.
    expect(navigateToMock).toHaveBeenCalledWith('/unavailable?next=%2Fpartners')
  })

  it('sends a surviving 401 to login rather than to the unavailable state', async () => {
    oidcState.loggedIn.value = true
    accessState.fetchImpl = async () => {
      throw { statusCode: 401 }
    }

    await authMiddleware(route('/partners'), route('/'))

    // Retrying is the one thing that cannot help an authentication failure, so
    // offering it would trap the caller on a page that keeps failing.
    expect(navigateToMock).not.toHaveBeenCalledWith(
      expect.stringContaining('/unavailable'),
    )
    expect(handleAuthFailureMock).toHaveBeenCalledWith('login', '/partners')
  })
})
