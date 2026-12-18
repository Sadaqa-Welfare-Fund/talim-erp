import { describe, expect, it, vi, beforeEach } from 'vitest'
import { callArg } from '../helpers/mock-calls'

const proxyRequestSpy = vi.fn()
const getUserSessionSpy = vi.fn()
const getRequestHeadersSpy = vi.fn()
const getRouterParamSpy = vi.fn()
const getRequestURLSpy = vi.fn()

vi.mock('h3', () => ({
  proxyRequest: (...args: unknown[]) => proxyRequestSpy(...args),
  getRequestHeaders: () => getRequestHeadersSpy(),
  getRouterParam: () => getRouterParamSpy(),
  getRequestURL: () => getRequestURLSpy(),
  defineEventHandler: (h: (e: unknown) => unknown) => h,
  createError: (e: { statusCode?: number; statusMessage?: string; data?: unknown }) => {
    const err = new Error(e.statusMessage ?? 'error') as Error & {
      statusCode?: number
      data?: unknown
    }
    err.statusCode = e.statusCode ?? 500
    err.data = e.data
    return err
  },
}))

vi.mock('nitropack/runtime', () => ({
  useRuntimeConfig: () => ({ apiGatewayUrl: 'http://gateway.local' }),
}))

vi.mock('nuxt-oidc-auth/runtime/server/utils/session.js', () => ({
  getUserSession: (...args: unknown[]) => getUserSessionSpy(...args),
  refreshUserSession: vi.fn(),
}))

import handler, { isValidProxyPath } from '~~/server/routes/api/proxy/[...path]'

const fakeEvent = { context: {}, node: { req: {}, res: {} } } as never

describe('proxy bearer attachment (session-content)', () => {
  beforeEach(() => {
    proxyRequestSpy.mockReset()
    getUserSessionSpy.mockReset()
    getRequestHeadersSpy.mockReset().mockReturnValue({ 'content-type': 'application/json' })
    getRouterParamSpy.mockReset().mockReturnValue('api/identity/me')
    getRequestURLSpy.mockReset().mockReturnValue({ search: '', origin: 'http://localhost:3000' })
  })

  it('session carries accessToken → proxy attaches Authorization: Bearer', async () => {
    getUserSessionSpy.mockResolvedValue({ accessToken: 'eyJ.fake.token' })
    await handler(fakeEvent)
    expect(proxyRequestSpy).toHaveBeenCalledOnce()
    const opts = callArg(proxyRequestSpy, 2) as { headers: Record<string, string> }
    expect(opts.headers.Authorization).toBe('Bearer eyJ.fake.token')
  })

  it('session missing accessToken (exposeAccessToken misconfig) → 401, no forward', async () => {
    getUserSessionSpy.mockResolvedValue({})
    let caught: { statusCode?: number; data?: unknown } | undefined
    try {
      await handler(fakeEvent)
    } catch (err) {
      caught = err as typeof caught
    }
    expect(proxyRequestSpy).not.toHaveBeenCalled()
    expect(caught?.statusCode).toBe(401)
    expect(caught?.data).toMatchObject({ type: 'NoSession' })
  })

  it('forwards only allow-listed headers, dropping arbitrary x-*', async () => {
    getUserSessionSpy.mockResolvedValue({ accessToken: 't' })
    getRequestHeadersSpy.mockReturnValue({
      'x-correlation-id': 'corr-123',
      'content-type': 'application/json',
      accept: 'application/json',
      'accept-language': 'en-AU',
      'if-none-match': 'W/"abc"',
    })
    await handler(fakeEvent)
    const opts = callArg(proxyRequestSpy, 2) as { headers: Record<string, string> }
    expect(opts.headers['content-type']).toBe('application/json')
    expect(opts.headers.accept).toBe('application/json')
    expect(opts.headers['accept-language']).toBe('en-AU')
    expect(opts.headers['if-none-match']).toBe('W/"abc"')
    expect(opts.headers['x-correlation-id']).toBeUndefined()
  })

  it('forwards to the configured gateway with the captured path + query', async () => {
    getUserSessionSpy.mockResolvedValue({ accessToken: 't' })
    getRouterParamSpy.mockReturnValue('api/partners')
    getRequestURLSpy.mockReturnValue({ search: '?page=2', origin: 'http://localhost:3000' })
    await handler(fakeEvent)
    expect(callArg(proxyRequestSpy, 1)).toBe('http://gateway.local/api/partners?page=2')
  })

  it('does not forward Host or Cookie', async () => {
    getUserSessionSpy.mockResolvedValue({ accessToken: 't' })
    getRequestHeadersSpy.mockReturnValue({
      host: 'localhost:3000',
      cookie: 'oidc=sealed',
      accept: 'application/json',
    })
    await handler(fakeEvent)
    const opts = callArg(proxyRequestSpy, 2) as { headers: Record<string, string> }
    expect(opts.headers.host).toBeUndefined()
    expect(opts.headers.cookie).toBeUndefined()
    expect(opts.headers.accept).toBe('application/json')
  })

  it('does not forward hop-by-hop headers incl. content-length', async () => {
    getUserSessionSpy.mockResolvedValue({ accessToken: 't' })
    getRequestHeadersSpy.mockReturnValue({
      connection: 'keep-alive',
      'transfer-encoding': 'chunked',
      'content-length': '42',
      upgrade: 'websocket',
      accept: 'application/json',
    })
    await handler(fakeEvent)
    const opts = callArg(proxyRequestSpy, 2) as { headers: Record<string, string> }
    expect(opts.headers.connection).toBeUndefined()
    expect(opts.headers['transfer-encoding']).toBeUndefined()
    expect(opts.headers['content-length']).toBeUndefined()
    expect(opts.headers.upgrade).toBeUndefined()
  })

  it('allows same-origin POST, rejects cross-origin POST (CSRF)', async () => {
    getUserSessionSpy.mockResolvedValue({ accessToken: 't' })
    getRequestHeadersSpy.mockReturnValue({ origin: 'http://localhost:3000' })
    await handler({ ...(fakeEvent as object), method: 'POST' } as never)
    expect(proxyRequestSpy).toHaveBeenCalledOnce()

    proxyRequestSpy.mockReset()
    getRequestHeadersSpy.mockReturnValue({ origin: 'https://evil.example' })
    let caught: { statusCode?: number; data?: unknown } | undefined
    try {
      await handler({ ...(fakeEvent as object), method: 'POST' } as never)
    } catch (err) {
      caught = err as typeof caught
    }
    expect(proxyRequestSpy).not.toHaveBeenCalled()
    expect(caught?.statusCode).toBe(403)
    expect(caught?.data).toMatchObject({ type: 'CsrfOriginMismatch' })
  })

  it('rejects path traversal before forwarding', async () => {
    getUserSessionSpy.mockResolvedValue({ accessToken: 't' })
    for (const path of ['api/../admin', '/api/partners', 'api/foo\0bar', 'api/%2e%2e/admin']) {
      proxyRequestSpy.mockClear()
      getRouterParamSpy.mockReturnValue(path)
      let caught: { statusCode?: number } | undefined
      try {
        await handler(fakeEvent)
      } catch (err) {
        caught = err as typeof caught
      }
      expect(proxyRequestSpy, `reject ${path}`).not.toHaveBeenCalled()
      expect(caught?.statusCode, `reject ${path}`).toBe(400)
    }
  })
})

describe('isValidProxyPath', () => {
  it('accepts normal paths', () => {
    expect(isValidProxyPath('api/partners/123')).toBe(true)
    expect(isValidProxyPath('api/identity/me')).toBe(true)
  })
  it('rejects empty, leading-slash, null byte, traversal, %2e', () => {
    expect(isValidProxyPath('')).toBe(false)
    expect(isValidProxyPath('/api/partners')).toBe(false)
    expect(isValidProxyPath('api/foo\0bar')).toBe(false)
    expect(isValidProxyPath('api/../admin')).toBe(false)
    expect(isValidProxyPath('api/%2E%2E/admin')).toBe(false)
    expect(isValidProxyPath('api/%252e%252e/admin')).toBe(false)
  })
})
