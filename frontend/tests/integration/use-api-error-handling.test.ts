import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockNuxtImport } from '@nuxt/test-utils/runtime'
import { setAppToastHandle } from '~~/layers/shared/composables/useAppToast'

const handleAuthFailureMock = vi.hoisted(() => vi.fn())
const refreshSessionMock = vi.hoisted(() => vi.fn())
const toastAddMock = vi.hoisted(() => vi.fn())
const useRouteMock = vi.hoisted(() => vi.fn(() => ({ fullPath: '/partners/42' })))

vi.stubGlobal('$fetch', Object.assign(vi.fn(), { create: vi.fn(() => vi.fn()) }))

beforeEach(() => {
  toastAddMock.mockReset()
  setAppToastHandle({ add: toastAddMock })
})

mockNuxtImport('useAuth', () => () => ({
  handleAuthFailure: handleAuthFailureMock,
  refreshSession: refreshSessionMock,
}))
mockNuxtImport('useRoute', () => useRouteMock)

import { useApi } from '~~/layers/shared/composables/useApi'

interface RetryOptions {
  _refreshAttempted?: boolean
  _refreshSucceeded?: boolean
  _redirectPath?: string
  _forbidden?: 'redirect' | 'soft'
  _toast?: boolean
  _silent?: boolean
}
type ErrorHandler = (status: number, body?: unknown, options?: RetryOptions) => Promise<void>
function getHandler() {
  return (useApi() as unknown as { _onResponseError: ErrorHandler })._onResponseError
}

describe('useApi onResponseError', () => {
  it('first 401 → refresh (ofetch retries)', async () => {
    handleAuthFailureMock.mockReset()
    refreshSessionMock.mockReset().mockResolvedValue(true)
    const opts: RetryOptions = {}
    await getHandler()(401, undefined, opts)
    expect(refreshSessionMock).toHaveBeenCalledOnce()
    expect(handleAuthFailureMock).not.toHaveBeenCalled()
    expect(opts._refreshAttempted).toBe(true)
  })

  it('first 401 — refresh fails → handleAuthFailure(login, path) + throws', async () => {
    handleAuthFailureMock.mockReset()
    refreshSessionMock.mockReset().mockResolvedValue(false)
    await expect(getHandler()(401, undefined, {})).rejects.toThrow()
    expect(handleAuthFailureMock).toHaveBeenCalledWith('login', '/partners/42')
  })

  it('second 401 after successful refresh → 503 toast, no re-login (no loop)', async () => {
    handleAuthFailureMock.mockReset()
    toastAddMock.mockReset()
    const opts: RetryOptions = { _refreshAttempted: true, _refreshSucceeded: true }
    await expect(getHandler()(401, undefined, opts)).rejects.toThrow()
    expect(toastAddMock).toHaveBeenCalledOnce()
    expect(handleAuthFailureMock).not.toHaveBeenCalled()
  })

  it('403 → handleAuthFailure(access-denied), no toast', async () => {
    handleAuthFailureMock.mockReset()
    toastAddMock.mockReset()
    await getHandler()(403)
    expect(handleAuthFailureMock).toHaveBeenCalledWith('access-denied')
    expect(toastAddMock).not.toHaveBeenCalled()
  })

  it('403 with an explicit redirect policy behaves like the default', async () => {
    handleAuthFailureMock.mockReset()
    toastAddMock.mockReset()
    await getHandler()(403, undefined, { _forbidden: 'redirect' })
    expect(handleAuthFailureMock).toHaveBeenCalledWith('access-denied')
    expect(toastAddMock).not.toHaveBeenCalled()
  })

  it('soft 403 → toast, NO redirect (the form survives)', async () => {
    handleAuthFailureMock.mockReset()
    toastAddMock.mockReset()
    await getHandler()(403, undefined, { _forbidden: 'soft' })
    expect(handleAuthFailureMock).not.toHaveBeenCalled()
    expect(toastAddMock).toHaveBeenCalledOnce()
  })

  it('soft 403 with toast off → no toast, no redirect (the caller words it)', async () => {
    handleAuthFailureMock.mockReset()
    toastAddMock.mockReset()
    await getHandler()(403, undefined, { _forbidden: 'soft', _toast: false })
    expect(handleAuthFailureMock).not.toHaveBeenCalled()
    expect(toastAddMock).not.toHaveBeenCalled()
  })

  it('toast off does not silence a 500', async () => {
    toastAddMock.mockReset()
    await getHandler()(500, undefined, { _forbidden: 'soft', _toast: false })
    expect(toastAddMock).toHaveBeenCalledOnce()
  })

  it('post carries the toast flag only when it is turned off', async () => {
    const api = useApi()
    const sent = api.apiFetch as unknown as ReturnType<typeof vi.fn>

    await api.post('/api/srm/catalogues/tags', [{ name: 'x' }], { forbidden: 'soft', toast: false })
    await api.post('/api/srm/catalogues/tags', [{ name: 'x' }], { forbidden: 'soft' })

    expect(sent.mock.calls[0]![1]).toMatchObject({ method: 'POST', _forbidden: 'soft', _toast: false })
    expect(sent.mock.calls[1]![1]).not.toHaveProperty('_toast')
  })

  // `silent`: the caller reports EVERY failure itself. The member lifecycle actions need this: a 409 there is a
  // guard refusal whose `detail` names the guard, and the generic "Already recorded" toast would contradict it.
  it('silent 409 → no toast', async () => {
    toastAddMock.mockReset()
    await getHandler()(409, { detail: 'This is the last active member who can manage access.' }, { _silent: true })
    expect(toastAddMock).not.toHaveBeenCalled()
  })

  it('silent 500 → no toast', async () => {
    toastAddMock.mockReset()
    await getHandler()(500, undefined, { _silent: true })
    expect(toastAddMock).not.toHaveBeenCalled()
  })

  it('silent soft 403 → no toast, no redirect', async () => {
    handleAuthFailureMock.mockReset()
    toastAddMock.mockReset()
    await getHandler()(403, undefined, { _forbidden: 'soft', _silent: true })
    expect(toastAddMock).not.toHaveBeenCalled()
    expect(handleAuthFailureMock).not.toHaveBeenCalled()
  })

  it('silent does not alter 401 handling', async () => {
    handleAuthFailureMock.mockReset()
    refreshSessionMock.mockReset().mockResolvedValue(false)
    await expect(getHandler()(401, undefined, { _silent: true })).rejects.toThrow()
    expect(refreshSessionMock).toHaveBeenCalledOnce()
    expect(handleAuthFailureMock).toHaveBeenCalledWith('login', '/partners/42')
  })

  it('del carries the forbidden and silent flags, and omits both without options', async () => {
    const api = useApi()
    const sent = api.apiFetch as unknown as ReturnType<typeof vi.fn>

    await api.del('/api/identity/users/L1', { forbidden: 'soft', silent: true })
    await api.del('/api/identity/users/L1')

    expect(sent.mock.calls[0]![1]).toMatchObject({ method: 'DELETE', _forbidden: 'soft', _silent: true })
    expect(sent.mock.calls[1]![1]).not.toHaveProperty('_forbidden')
    expect(sent.mock.calls[1]![1]).not.toHaveProperty('_silent')
  })

  it('soft policy does not alter 401 handling', async () => {
    handleAuthFailureMock.mockReset()
    refreshSessionMock.mockReset().mockResolvedValue(true)
    const opts: RetryOptions = { _forbidden: 'soft' }
    await getHandler()(401, undefined, opts)
    expect(refreshSessionMock).toHaveBeenCalledOnce()
    expect(handleAuthFailureMock).not.toHaveBeenCalled()
    expect(opts._refreshAttempted).toBe(true)
  })

  it('soft policy does not alter 422 handling', async () => {
    handleAuthFailureMock.mockReset()
    toastAddMock.mockReset()
    await getHandler()(422, { errors: { name: ['Name is required'] } }, { _forbidden: 'soft' })
    expect(toastAddMock).toHaveBeenCalledOnce()
    expect(toastAddMock).toHaveBeenCalledWith(
      expect.objectContaining({ description: 'Name is required' }),
    )
    expect(handleAuthFailureMock).not.toHaveBeenCalled()
  })

  it('5xx → toast first ProblemDetails field, no redirect', async () => {
    handleAuthFailureMock.mockReset()
    toastAddMock.mockReset()
    await getHandler()(422, { errors: { name: ['Name is required'] }, title: 'Validation' })
    expect(toastAddMock).toHaveBeenCalledOnce()
    expect(toastAddMock).toHaveBeenCalledWith(
      expect.objectContaining({ description: 'Name is required' }),
    )
    expect(handleAuthFailureMock).not.toHaveBeenCalled()
  })

  it('put carries the forbidden policy, and omits the flag without one', async () => {
    const api = useApi()
    const sent = api.apiFetch as unknown as ReturnType<typeof vi.fn>

    await api.put('/api/notifications/preferences', { channel: 'InApp', isEnabled: false }, { forbidden: 'soft' })
    await api.put('/api/notifications/preferences', { channel: 'InApp', isEnabled: false })

    // Writing notification preferences needs a grant that READING them does
    // not, so a 403 there is a revoked toggle, not a lost page. Without the
    // flag reaching the interceptor, the policy is unreachable from `put` and
    // the caller is sent to `/no-access` over a switch.
    expect(sent.mock.calls[0]![1]).toMatchObject({ method: 'PUT', _forbidden: 'soft' })
    // Absent, not `'redirect'`: every existing `put` keeps the exact options
    // object it had before this argument existed.
    expect(sent.mock.calls[1]![1]).not.toHaveProperty('_forbidden')
  })

  // The status code belongs in the logs. It used to be BOTH slots of the toast — the summary was
  // `Request failed (400)` and it was also the fallback description — so a response with no usable body said
  // the same unusable sentence twice.
  it('a rejected submission names the outcome and repeats the server\'s sentence', async () => {
    toastAddMock.mockReset()
    await getHandler()(400, { errors: { Name: ["A partner named 'Test' already exists."] } })

    expect(toastAddMock).toHaveBeenCalledWith(
      expect.objectContaining({
        title: "Couldn't save",
        description: "A partner named 'Test' already exists.",
      }),
    )
  })

  it.each([
    [400, {}, "Couldn't complete that request"],
    [404, {}, "Couldn't find that record"],
    [409, {}, 'Already recorded'],
    [429, {}, 'Too many requests'],
    [500, {}, 'Something went wrong on our side'],
    [418, {}, 'Something went wrong'],
  ])('status %i carries a human summary rather than the code', async (status, body, summary) => {
    toastAddMock.mockReset()
    await getHandler()(status, body)

    expect(toastAddMock).toHaveBeenCalledWith(expect.objectContaining({ title: summary }))
  })

  it('never puts the status code in front of the user', async () => {
    for (const status of [400, 404, 409, 429, 500]) {
      toastAddMock.mockReset()
      await getHandler()(status, {})

      const payload = toastAddMock.mock.calls[0]![0] as { title: string; description?: string }
      expect(`${payload.title} ${payload.description ?? ''}`).not.toMatch(/Request failed|\b(400|404|409|429|500)\b/)
    }
  })

  it("a body with nothing to say still gets a description, not the code", async () => {
    toastAddMock.mockReset()
    await getHandler()(500)

    const payload = toastAddMock.mock.calls[0]![0] as { title: string; description?: string }
    expect(payload.description).toBe('The action may not have completed. Try again in a moment.')
  })

  it('parallel 401s share ONE in-flight refresh', async () => {
    handleAuthFailureMock.mockReset()
    let resolve: ((v: boolean) => void) | null = null
    refreshSessionMock.mockReset().mockImplementation(
      () =>
        new Promise<boolean>((r) => {
          resolve = r
        }),
    )
    const handler = getHandler()
    const p1 = handler(401, undefined, {})
    const p2 = handler(401, undefined, {})
    await new Promise((r) => setTimeout(r, 0))
    expect(refreshSessionMock).toHaveBeenCalledOnce()
    resolve!(true)
    await Promise.all([p1, p2])
    expect(refreshSessionMock).toHaveBeenCalledOnce()
  })
})
