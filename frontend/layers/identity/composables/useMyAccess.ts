import { IdentityRoutes } from '../constants/routes'
import type { MyAccessResponse } from '../types'
import { hasPermission as pureHasPermission } from '~~/layers/shared/utils/permission-checks'

/**
 * The HTTP status a rejected fetch carries, wherever it hid it.
 *
 * Exported because `auth.global` has to tell an authentication failure from an
 * unreachable backend, and the two arrive at the same `catch`. Duplicating the
 * shape check there is how it drifts from this one.
 */
export function errorStatus(error: unknown): number | undefined {
  const e = error as { statusCode?: number, response?: { status?: number } }
  return e?.statusCode ?? e?.response?.status
}

/**
 * Fetches + caches the current user's identity and flat authz from
 * GET /api/identity/me, stored in useState (one network call per session).
 *
 * Status policy (owned HERE so auth.global is the single /me decision-maker):
 *   200                → cached, WHATEVER IT CARRIES. Four situations arrive
 *                        this way and only one of them is authorisation; the
 *                        other three are read off the body, not off a status.
 *   401 (client)       → refresh once + retry (an expired token), else rethrow.
 *   401 (SSR)/5xx/net  → rethrow WITHOUT caching. The middleware answers with
 *                        the unavailable state.
 *
 * THERE IS NO 403 OR 404 ARM, and their absence is the contract rather than an
 * omission. `/me` is the one endpoint with no policy, so it cannot forbid; and a
 * caller with no mirrored user is a `200` carrying a null `id`, not a `404` —
 * "not provisioned yet" is a state, not a missing record.
 *
 * There WAS one, and it cached a fabricated response whose `isActive` was
 * `false` while the contract reports an unprovisioned caller as ACTIVE. Nothing
 * read the flag, so it sat inert until the screens that read it were written —
 * at which point it would have told somebody who was never granted access that
 * theirs had been revoked.
 *
 * Uses `useRequestFetch` (NOT useApi) so (a) the incoming request cookies are
 * forwarded during SSR — a bare `$fetch` does not, which would 401 the proxy and
 * silently fail the gate on a hard load — and (b) useApi's own 403→/no-access
 * interceptor does not fire from inside this call.
 */
export function useMyAccess() {
  const accessData = useState<MyAccessResponse | null>('my-access', () => null)
  const loaded = useState<boolean>('my-access-loaded', () => false)
  const requestFetch = useRequestFetch()
  const auth = useAuth()

  function load(): Promise<MyAccessResponse> {
    return requestFetch<MyAccessResponse>(`/api/proxy${IdentityRoutes.me}`, { method: 'GET' })
  }

  async function fetch(): Promise<void> {
    if (loaded.value) return

    // Up to 2 attempts: original, then one client-side refresh+retry on an
    // expired-token 401. Both attempts share the same status classification.
    for (let attempt = 0; attempt < 2; attempt++) {
      try {
        accessData.value = await load()
        break
      }
      catch (error) {
        const status = errorStatus(error)
        if (
          status === 401
          && import.meta.client
          && attempt === 0
          && (await auth.refreshSession())
        ) {
          continue // retry once with the refreshed token
        }
        // SSR 401 / 5xx / network / refresh-failed. Nothing is cached and
        // nothing is invented: the caller could not be identified, and the
        // middleware says so rather than admitting them to an empty app.
        throw error
      }
    }
    loaded.value = true
  }

  /** Case-insensitive membership over the caller's flat permission list. */
  function hasPermission(permission: string): boolean {
    return pureHasPermission(accessData.value?.permissions, permission)
  }

  /** Whether the caller holds an assigned app role (by key). */
  function hasRole(roleKey: string): boolean {
    return !!accessData.value?.roles.includes(roleKey)
  }

  return {
    permissions: computed<string[]>(() => accessData.value?.permissions ?? []),
    roles: computed<string[]>(() => accessData.value?.roles ?? []),
    /** Keycloak subject — the durable identity key (never null once loaded). */
    externalId: computed<string | null>(() => accessData.value?.externalId ?? null),
    /** Local user id — null when the account is not yet mirrored. */
    id: computed<string | null>(() => accessData.value?.id ?? null),
    /**
     * The LOCAL DEACTIVATION SWITCH, not a provisioning state.
     *
     * Read only to choose what `/no-access` says, never to decide the gate.
     * During the deactivation window it reports `true` with permissions already
     * resolved, and after the mirror syncs it reports `false` with them empty —
     * so it is the wrong field to gate on at both ends of that window, and the
     * permission list is the one that is right at both.
     *
     * Defaults to `true` when nothing is loaded, matching the endpoint: an
     * unprovisioned caller is reported ACTIVE, because the flag says whether
     * access was taken away rather than whether it was ever given.
     */
    isActive: computed<boolean>(() => accessData.value?.isActive ?? true),
    displayName: computed<string>(() => accessData.value?.displayName ?? ''),
    loaded,
    fetch,
    hasPermission,
    hasRole,
  }
}
