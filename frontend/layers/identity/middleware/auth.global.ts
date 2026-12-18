/**
 * Global auth gate on every navigation.
 *
 * FOUR OUTCOMES OF ONE READ, and the whole point of this file is not to collapse
 * them:
 *
 *   permissions populated       → the app
 *   no permissions              → /no-access, which picks its own message
 *   the read failed             → /unavailable, which offers to try again
 *   not signed in               → the login path
 *
 * The gate itself counts PERMISSIONS and nothing else. `id` and `isActive` are
 * on the response and choose what `/no-access` says; neither decides the
 * verdict. Gating on `isActive` would look tighter and be wrong in both
 * directions: during the deactivation window it reports `true` with permissions
 * already resolved, and after the mirror syncs it reports `false` with them
 * empty. The permission list is the field that is right at both moments.
 */
import { errorStatus } from '../composables/useMyAccess'

const EXEMPT_PATHS = new Set<string>(['/auth/error', '/no-access', '/unavailable'])

export default defineNuxtRouteMiddleware(async (to) => {
  if (EXEMPT_PATHS.has(to.path)) return

  const { loggedIn, currentProvider } = useOidcAuth()
  if (!loggedIn.value) {
    if (import.meta.client && currentProvider.value) {
      const refreshed = await useAuth().refreshSession()
      if (!(refreshed && loggedIn.value)) {
        return useAuth().handleAuthFailure('login', to.fullPath)
      }
    } else {
      return useAuth().handleAuthFailure('login', to.fullPath)
    }
  }

  const access = useMyAccess()
  try {
    await access.fetch()
  }
  catch (error) {
    // A 401 that survived the refresh is an AUTHENTICATION failure and has its
    // own destination. Sending it to /unavailable would invite a retry that
    // fails until the caller signs in — the one thing that page cannot fix.
    if (errorStatus(error) === 401) {
      return useAuth().handleAuthFailure('login', to.fullPath)
    }

    // Everything else: the backend could not be asked. NOT admitted to the app.
    // Permissions never loaded, so every control would be hidden and every
    // request would error — an empty shell covered in red toasts, saying
    // nothing. That is not failing open, it is failing open into an app that is
    // not there.
    //
    // The intended path rides along so a successful retry resumes it instead of
    // dropping the caller on the dashboard.
    setPageLayout('auth')
    return navigateTo(`/unavailable?next=${encodeURIComponent(to.fullPath)}`)
  }

  // Gate on the flat permission list: an authenticated caller with no
  // permissions does not enter, whichever of the three reasons applies.
  if (access.permissions.value.length === 0) {
    setPageLayout('auth')
    return navigateTo('/no-access')
  }
})
