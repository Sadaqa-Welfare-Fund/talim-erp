import {
  createError,
  defineEventHandler,
  getRequestHeaders,
  getRequestURL,
  getRouterParam,
  proxyRequest,
} from 'h3'
import { useRuntimeConfig } from 'nitropack/runtime'
// .js extension is REQUIRED at runtime: the library's exports map "./runtime/*"
// has no extension and Nitro/Node ESM need it. Confirmed in Task 3 Step 1
// (nuxt-oidc-auth resolved to 1.0.0-beta.11; session is FLAT: session.accessToken,
// which requires exposeAccessToken: true on the Keycloak provider).
import { getUserSession } from 'nuxt-oidc-auth/runtime/server/utils/session.js'

const STRIPPED_HEADERS = new Set([
  'cookie',
  'host',
  'connection',
  'keep-alive',
  'proxy-authenticate',
  'proxy-authorization',
  'te',
  'trailer',
  'transfer-encoding',
  'upgrade',
  'content-length',
])

/** Drop hop-by-hop headers (case-insensitive) by rebuilding, not deleting. */
function withoutHopByHop(headers: Record<string, string>): Record<string, string> {
  return Object.fromEntries(
    Object.entries(headers).filter(([key]) => !STRIPPED_HEADERS.has(key.toLowerCase())),
  )
}

const FORWARDED_HEADERS = [
  'accept',
  'content-type',
  'accept-language',
  'range',
  'if-none-match',
  'if-modified-since',
] as const

function buildForwardedHeaders(inbound: Record<string, string>): Record<string, string> {
  const out: Record<string, string> = {}
  for (const [key, value] of Object.entries(inbound)) {
    if (value === undefined) continue
    if (FORWARDED_HEADERS.includes(key.toLowerCase() as (typeof FORWARDED_HEADERS)[number])) {
      out[key] = value
    }
  }
  return out
}

const STATE_CHANGING_METHODS = new Set(['POST', 'PUT', 'PATCH', 'DELETE'])

function originOf(value: string | undefined): string | undefined {
  if (!value) return undefined
  try {
    return new URL(value).origin
  } catch {
    return undefined
  }
}

/** Reject traversal + control characters before forwarding to the gateway. */
export function isValidProxyPath(path: string): boolean {
  if (!path) return false
  if (path.startsWith('/')) return false
  if (path.includes('\0')) return false
  if (path.includes('..')) return false
  if (/%2[eE]/.test(path)) return false
  // Reject encoded '%' so a double-encoded traversal (%252e%252e) can't slip past
  // a single-decode here and resolve to '../' if the gateway decodes again.
  if (/%25/.test(path)) return false
  return true
}

export default defineEventHandler(async (event) => {
  const session = await getUserSession(event)
  const accessToken = (session as { accessToken?: string } | null)?.accessToken
  if (!accessToken) {
    throw createError({
      statusCode: 401,
      statusMessage: 'Unauthorized',
      data: { type: 'NoSession', detail: 'No active session' },
    })
  }

  const config = useRuntimeConfig()
  const path = getRouterParam(event, 'path') ?? ''
  if (!isValidProxyPath(path)) {
    throw createError({
      statusCode: 400,
      statusMessage: 'Bad Request',
      data: { type: 'InvalidPath', detail: 'proxy path failed validation' },
    })
  }

  // getRouterParam drops the query string and proxyRequest does not re-attach it,
  // so forward it explicitly or every paginated/filtered GET loses its params.
  const requestUrl = getRequestURL(event)
  const target = `${config.apiGatewayUrl.replace(/\/$/, '')}/${path}${requestUrl.search}`
  const inboundHeaders = getRequestHeaders(event) as Record<string, string>

  const method = (event.method ?? event.node?.req?.method ?? 'GET').toUpperCase()
  if (STATE_CHANGING_METHODS.has(method)) {
    // Behind a reverse proxy the Host header (and thus requestUrl.origin) is the
    // internal upstream, not the public URL — compare against the configured app
    // origin when set (normalized via originOf so a trailing slash/path is tolerated),
    // else the request origin (dev/same-origin).
    const allowedOrigin = originOf(config.appOrigin) ?? requestUrl.origin
    const requestOrigin = originOf(inboundHeaders.origin) ?? originOf(inboundHeaders.referer)
    if (requestOrigin === undefined || requestOrigin !== allowedOrigin) {
      throw createError({
        statusCode: 403,
        statusMessage: 'Forbidden',
        data: { type: 'CsrfOriginMismatch', detail: 'request origin not allowed' },
      })
    }
  }

  const headers = withoutHopByHop({
    ...buildForwardedHeaders(inboundHeaders),
    Authorization: `Bearer ${accessToken}`,
  })
  return proxyRequest(event, target, { headers })
})
