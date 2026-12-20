import { describe, expect, it, vi, beforeEach } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { callArg } from '../helpers/mock-calls'

const { navigateToMock, oidcState, cookieRef } = vi.hoisted(() => ({
  navigateToMock: vi.fn(),
  oidcState: {
    loggedIn: { value: true },
    user: {
      value: {
        user: {
          sub: 'u1',
          email: 'a@b.c',
          name: 'A B',
          preferredUsername: 'a.b',
          roles: ['Admin'],
          expiresAt: null,
        },
      },
    },
    currentProvider: { value: 'keycloak' },
    refresh: vi.fn(),
    login: vi.fn(),
    logout: vi.fn(),
  },
  cookieRef: { value: null as string | null },
}))

mockNuxtImport('navigateTo', () => navigateToMock)
mockNuxtImport('useOidcAuth', () => () => oidcState)
mockNuxtImport('useCookie', () => () => cookieRef)

import { useAuth } from '~~/layers/identity/composables/useAuth'

describe('useAuth', () => {
  beforeEach(() => {
    navigateToMock.mockReset()
    cookieRef.value = null
  })

  it('exposes the normalized user and roles', () => {
    const { user, roles, hasRole, hasAnyRole } = useAuth()
    expect(user.value?.email).toBe('a@b.c')
    expect(roles.value).toEqual(['Admin'])
    expect(hasRole('Admin')).toBe(true)
    expect(hasAnyRole('PM', 'Admin')).toBe(true)
    expect(hasRole('Viewer')).toBe(false)
  })

  it('handleAuthFailure(access-denied) → navigates to /no-access', async () => {
    await useAuth().handleAuthFailure('access-denied')
    expect(navigateToMock).toHaveBeenCalledWith('/no-access')
  })

  it('handleAuthFailure(login) → login route with sanitized callbackRedirectUrl', async () => {
    await useAuth().handleAuthFailure('login', '/partners/42')
    const arg = callArg(navigateToMock, 0) as string
    expect(arg).toContain('/auth/keycloak/login?')
    expect(arg).toContain('callbackRedirectUrl=%2Fpartners%2F42')
  })

  it('handleAuthFailure(login) rejects unsafe redirect paths (// and /auth/) → falls back to /', async () => {
    await useAuth().handleAuthFailure('login', '//evil.example')
    expect(callArg(navigateToMock, 0)).toContain('callbackRedirectUrl=%2F')
    expect(callArg(navigateToMock, 0)).not.toContain('evil')
  })

  it('refreshSession returns true when oidc.refresh resolves', async () => {
    oidcState.refresh.mockResolvedValueOnce(undefined)
    expect(await useAuth().refreshSession()).toBe(true)
  })

  it('refreshSession returns false when oidc.refresh throws', async () => {
    oidcState.refresh.mockRejectedValueOnce(new Error('expired'))
    expect(await useAuth().refreshSession()).toBe(false)
  })
})
