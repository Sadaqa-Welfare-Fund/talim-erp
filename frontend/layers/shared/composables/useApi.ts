import type { PaginatedResponse, ProblemDetails } from '~/types'
import { createDedupedFetcher } from './createDedupedFetcher'

/**
 * What a failure toast says. A pair, because a toast has two slots and both of them used to be the status code.
 *
 * "Request failed (400)" told the user nothing they could act on, and it was ALSO the fallback description — so
 * a response with no usable body produced that sentence twice. Neither slot is allowed to be the raw status now.
 *
 * THE 400/422 SPLIT CARRIES A JUDGEMENT. "Couldn't save" is a claim about a write, so it is only made when the
 * problem carries a field error, which is what a rejected submission looks like. A 400 on a read is a bad query
 * parameter: nothing was going to be saved anyway, and saying otherwise would be a lie.
 *
 * `problem.title` is deliberately not used as the summary. What the server puts there is framework boilerplate
 * ("One or more validation errors occurred."), which is the class of text this function exists to replace. It
 * stays in the description chain, last, because a server that bothered to write its own title deserves to be
 * read.
 *
 * The 5xx description admits uncertainty on purpose: a failure that never reached a transaction boundary may or
 * may not have committed, and promising "nothing was saved" there would be a guess.
 */
function failureToast(
  status: number,
  problem: ProblemDetails | undefined,
  firstFieldError: string | undefined,
): { summary: string; detail: string } {
  // The server's own sentence, when it sent one.
  const serverText = problem?.detail ?? problem?.title
  const detail = (fallback: string) => firstFieldError ?? serverText ?? fallback

  if (status === 400 || status === 422) {
    return firstFieldError !== undefined
      ? { summary: "Couldn't save", detail: firstFieldError }
      : { summary: "Couldn't complete that request", detail: detail('The server could not accept that request.') }
  }
  if (status === 404) {
    return {
      summary: "Couldn't find that record",
      detail: detail('It may have been deleted, or you may not have access to it.'),
    }
  }
  if (status === 409) {
    return { summary: 'Already recorded', detail: detail('Something with those details already exists.') }
  }
  if (status === 429) {
    return { summary: 'Too many requests', detail: detail('Wait a moment and try again.') }
  }
  if (status >= 500) {
    return {
      summary: 'Something went wrong on our side',
      detail: detail('The action may not have completed. Try again in a moment.'),
    }
  }
  return { summary: 'Something went wrong', detail: detail('The action did not complete.') }
}

/**
 * Thin $fetch wrapper at /api/proxy. Methods return parsed body T; non-2xx
 * throws. 401 contract: first 401 → dedup'd refresh (ofetch auto-retries);
 * second 401 after a successful refresh → 503 toast (backend unhealthy, no
 * login loop); 4xx/5xx → toast.
 *
 * 403 contract — a per-call FORBIDDEN POLICY:
 *   'redirect' (DEFAULT) → handleAuthFailure('access-denied') → /no-access.
 *      Right for a page or store load: a 403 there means the user does not
 *      belong on that page.
 *   'soft' → toast, NO navigation, and the rejection still propagates to the
 *      caller. For fetches issued from inside a form or an embedded widget,
 *      where the redirect would unmount the form and destroy the user's draft
 *      over a resource that is merely secondary to what they are doing.
 */
// One in-flight refresh shared across concurrent 401s, via the shared dedup helper.
const refreshSessionDeduped = createDedupedFetcher(() => useAuth().refreshSession())

/** What a 403 does. See the forbidden-policy note above. */
export type ForbiddenPolicy = 'redirect' | 'soft'

/** Per-call options carried alongside the request. */
export interface ApiRequestOptions {
  forbidden?: ForbiddenPolicy
  /**
   * `false` silences the generic toast a SOFT 403 shows, so the caller can say what went wrong in its own words.
   *
   * The soft toast says "You do not have permission to view this data" — right for a picker's read, wrong for a
   * write. The inline catalogue create is the case: its 403 is a lost `manage` grant on a create, and it reports
   * that under the field. Only the soft-403 toast is affected; a 4xx/5xx still toasts. Defaults to `true`.
   */
  toast?: boolean
  /**
   * `true`: the caller reports EVERY failure itself — no generic 4xx/5xx toast and no soft-403 toast. 401 handling
   * (refresh / login) and the 403 policy are unchanged.
   *
   * Separate from `toast: false` on purpose: callers rely on that flag's narrower meaning ("a 4xx/5xx still toasts
   * once"). The member lifecycle actions need this one: their 409 is a guard refusal whose `detail` names the
   * guard, and the generic "Already recorded" toast would contradict it.
   */
  silent?: boolean
}

interface RetryFlaggedOptions {
  _refreshAttempted?: boolean
  _refreshSucceeded?: boolean
  _redirectPath?: string
  _forbidden?: ForbiddenPolicy
  _toast?: boolean
  _silent?: boolean
}

/**
 * Per-call options → the flag channel `_onResponseError` reads. Rides the same
 * ofetch options object as `_refreshAttempted` / `_redirectPath` rather than
 * introducing a second mechanism.
 */
function forbiddenFlag(
  opts?: ApiRequestOptions,
): { _forbidden?: ForbiddenPolicy, _toast?: boolean, _silent?: boolean } {
  return {
    ...(opts?.forbidden ? { _forbidden: opts.forbidden } : {}),
    // Only when turned OFF, so every existing call keeps the exact options object it had.
    ...(opts?.toast === false ? { _toast: false } : {}),
    // Only when turned ON, for the same reason.
    ...(opts?.silent ? { _silent: true } : {}),
  }
}

export function useApi() {
  const route = (() => {
    try {
      return useRoute()
    } catch {
      return null
    }
  })()

  const apiFetch = $fetch.create({
    baseURL: '/api/proxy',
    retry: 1,
    retryStatusCodes: [401],
    onRequest({ options }) {
      if (options.body instanceof FormData) return
      if (options.body == null) return
      const headers = new Headers(options.headers)
      if (!headers.has('Content-Type')) headers.set('Content-Type', 'application/json')
      options.headers = headers
    },
    async onResponseError({ response, options }) {
      await _onResponseError(response.status, response._data, options as RetryFlaggedOptions)
    },
  })

  async function _onResponseError(
    status: number,
    body: unknown,
    options?: RetryFlaggedOptions,
  ): Promise<void> {
    const auth = useAuth()
    if (status === 401) {
      if (options && !options._refreshAttempted) {
        options._refreshAttempted = true
        const refreshed = await refreshSessionDeduped()
        if (refreshed) {
          options._refreshSucceeded = true
          return
        }
        await auth.handleAuthFailure('login', options._redirectPath ?? route?.fullPath)
        throw createError({ statusCode: 401, statusMessage: 'Authentication required' })
      }
      if (options?._refreshSucceeded) {
        useAppToast().warn(
          'Service unavailable',
          'The server could not verify your session right now. Please retry in a moment.',
          6000,
        )
        throw createError({
          statusCode: 503,
          statusMessage: 'Backend could not validate the session',
        })
      }
      await auth.handleAuthFailure('login', options?._redirectPath ?? route?.fullPath)
      throw createError({ statusCode: 401, statusMessage: 'Authentication required' })
    }
    if (status === 403) {
      // 'soft' keeps the caller where they are. The rejection is NOT swallowed:
      // ofetch still throws, so the caller's own catch runs — which is exactly
      // what the pickers' `catch { }` already does.
      if (options?._forbidden === 'soft') {
        if (import.meta.client && options._toast !== false && !options._silent) {
          useAppToast().warn(
            'Not available to you',
            'You do not have permission to view this data. The rest of the page still works.',
            6000,
          )
        }
        return
      }
      await auth.handleAuthFailure('access-denied')
      return
    }
    if (import.meta.client && !options?._silent) {
      const problem = body as ProblemDetails | undefined
      const firstFieldError = problem?.errors
        ? Object.values(problem.errors).flat().find(Boolean)
        : undefined
      const { summary, detail } = failureToast(status, problem, firstFieldError)
      useAppToast().error(summary, detail)
    }
  }

  // `opts` is optional and defaults to the 'redirect' forbidden policy, so every
  // existing call site keeps its exact behaviour.
  async function get<T>(
    url: string,
    params?: Record<string, unknown>,
    opts?: ApiRequestOptions,
  ): Promise<T> {
    return apiFetch<T>(url, { method: 'GET', params, ...forbiddenFlag(opts) })
  }
  async function getPaged<T>(
    url: string,
    params?: Record<string, unknown>,
    opts?: ApiRequestOptions,
  ): Promise<PaginatedResponse<T>> {
    return apiFetch<PaginatedResponse<T>>(url, {
      method: 'GET',
      params,
      ...forbiddenFlag(opts),
    })
  }
  /**
   * `unknown[]` is in the body type because some endpoints take a TOP-LEVEL
   * ARRAY — the catalogue create routes do. Without it the only way to send one
   * was `as unknown as Record<string, unknown>`, a cast that hid the endpoint's
   * real shape from everyone reading the call site.
   *
   * `opts` is here for the same reason it is on `get`: a 403 is not always a
   * lost grant. Marking a notification read answers 403 when the row belongs to
   * somebody else, which means the caller's LIST is stale, and the default
   * policy would respond by navigating the reader to `/no-access` out of a page
   * they are entitled to.
   */
  async function post<T>(
    url: string,
    body?: Record<string, unknown> | unknown[] | BodyInit | null,
    opts?: ApiRequestOptions,
  ): Promise<T> {
    return apiFetch<T>(url, { method: 'POST', body, ...forbiddenFlag(opts) })
  }
  /**
   * `opts` is here for a case the READ of the same resource does not have.
   * Notification preferences are readable with `notifications.access` and
   * writable only with `notifications:preferences.manage`, and the page states
   * that split outright: it renders the toggles disabled and says so. A caller
   * whose `manage` grant is revoked while that page is open is still entitled
   * to be on it, so a 403 from the write must toast and roll the toggle back,
   * not navigate to `/no-access`, a page the middleware would let them leave
   * again immediately, because their `access` grant is intact.
   */
  async function put<T>(
    url: string,
    body?: Record<string, unknown> | BodyInit | null,
    opts?: ApiRequestOptions,
  ): Promise<T> {
    return apiFetch<T>(url, { method: 'PUT', body, ...forbiddenFlag(opts) })
  }
  async function del<T>(url: string, opts?: ApiRequestOptions): Promise<T> {
    return apiFetch<T>(url, { method: 'DELETE', ...forbiddenFlag(opts) })
  }

  return { get, getPaged, post, put, del, apiFetch, _onResponseError }
}
