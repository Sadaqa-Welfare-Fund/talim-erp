import type { AuthFailureReason, KeycloakUser } from '~~/layers/identity/types'
import {
  hasRole as pureHasRole,
  hasAnyRole as pureHasAnyRole,
} from '~~/layers/shared/utils/permission-checks'
import { rolesFromClaims } from '~~/layers/shared/utils/keycloak-roles'

/**
 * Single source of truth for auth state in Vue. Wraps nuxt-oidc-auth's
 * useOidcAuth() into a typed shape and centralises the redirect authority
 * (handleAuthFailure) shared with useApi and the global middleware.
 */
export function useAuth() {
  const oidc = useOidcAuth()

  const user = computed<KeycloakUser | null>(() => {
    const session = oidc.user.value as
      | {
          userName?: string
          userInfo?: { sub?: string; email?: string; name?: string; preferred_username?: string }
          claims?: Record<string, unknown>
          expireAt?: number
          user?: KeycloakUser
        }
      | undefined
    if (!session) return null
    const fromPlugin = session.user
    const info = session.userInfo ?? {}
    const userName = session.userName
    if (!fromPlugin && !info.sub && !info.email && !info.name && !userName) return null
    return {
      sub: fromPlugin?.sub ?? info.sub ?? userName ?? '',
      email: fromPlugin?.email ?? info.email ?? null,
      name: fromPlugin?.name ?? info.name ?? null,
      preferredUsername:
        fromPlugin?.preferredUsername ?? info.preferred_username ?? userName ?? null,
      roles: fromPlugin?.roles ?? rolesFromClaims(session.claims),
      expiresAt: fromPlugin?.expiresAt ?? session.expireAt ?? null,
    }
  })

  const roles = computed<string[]>(() => user.value?.roles ?? [])
  const loggedIn = computed<boolean>(() => oidc.loggedIn.value)

  function hasRole(name: string): boolean {
    return pureHasRole(roles.value, name)
  }
  function hasAnyRole(...names: string[]): boolean {
    return pureHasAnyRole(roles.value, ...names)
  }

  /**
   * Single redirect entry point for both middleware and useApi. Does NOT call
   * useRoute() (callers pass their path) because it can run from a $fetch
   * interceptor with no setup context. 'login' uses the library's documented
   * ?callbackRedirectUrl= param (must start with /, not //, not /auth/).
   */
  async function handleAuthFailure(reason: AuthFailureReason, redirectPath?: string) {
    if (reason === 'access-denied') {
      await navigateTo('/no-access')
      return
    }
    const safe =
      redirectPath &&
      redirectPath.startsWith('/') &&
      !redirectPath.startsWith('//') &&
      !redirectPath.startsWith('/auth/')
        ? redirectPath
        : '/'
    const forcePromptCookie = useCookie<string | null>('talim-force-login-prompt', {
      default: () => null,
      maxAge: 60 * 5,
      path: '/',
      sameSite: 'lax',
    })
    const params = new URLSearchParams({ callbackRedirectUrl: safe })
    if (forcePromptCookie.value) {
      params.set('prompt', 'login')
      forcePromptCookie.value = null
    }
    await navigateTo(`/auth/keycloak/login?${params.toString()}`, { external: true })
  }

  async function refreshSession(): Promise<boolean> {
    try {
      await oidc.refresh()
      return true
    } catch {
      return false
    }
  }

  function login() {
    return oidc.login()
  }

  async function logout() {
    const forcePromptCookie = useCookie<string | null>('talim-force-login-prompt', {
      default: () => null,
      maxAge: 60 * 5,
      path: '/',
      sameSite: 'lax',
    })
    forcePromptCookie.value = '1'
    return oidc.logout()
  }

  return {
    user,
    roles,
    loggedIn,
    hasRole,
    hasAnyRole,
    handleAuthFailure,
    refreshSession,
    login,
    logout,
  }
}
