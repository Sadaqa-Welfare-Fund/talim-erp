/**
 * Boot-time auth-config validation. The pure validateAuthConfig is unit-tested;
 * the Nitro plugin calls it once and throws in prod / warns in dev.
 */
type Env = Record<string, string | undefined>

export function validateAuthConfig(
  env: Env,
  isProd: boolean,
): { errors: string[]; warnings: string[] } {
  const errors: string[] = []
  const warnings: string[] = []
  const bucket = (msg: string) => (isProd ? errors : warnings).push(msg)

  const gatewayUrl = env.NUXT_API_GATEWAY_URL
  if (!gatewayUrl) {
    bucket('NUXT_API_GATEWAY_URL is not set — proxy will fall back to http://localhost:5120')
  } else {
    try {
      new URL(gatewayUrl)
    } catch {
      errors.push(`NUXT_API_GATEWAY_URL is not a valid URL: "${gatewayUrl}"`)
    }
  }

  if (!env.NUXT_OIDC_PROVIDERS_KEYCLOAK_CLIENT_SECRET) {
    bucket(
      'NUXT_OIDC_PROVIDERS_KEYCLOAK_CLIENT_SECRET is not set — confidential client auth will fail',
    )
  }

  // Sealing passwords: >= 48 chars (h3 useSession passwords).
  const MIN = 48
  for (const name of ['NUXT_OIDC_SESSION_SECRET', 'NUXT_OIDC_AUTH_SESSION_SECRET'] as const) {
    const value = env[name]
    if (!value) bucket(`${name} is not set — sessions will not survive restarts`)
    else if (value.length < MIN)
      bucket(
        `${name} is shorter than ${MIN} characters — generate with \`openssl rand -base64 48\``,
      )
  }

  // AES key: MUST base64-decode to 16/24/32 bytes. A long string is an INVALID key.
  const tokenKey = env.NUXT_OIDC_TOKEN_KEY
  if (!tokenKey) {
    bucket(
      'NUXT_OIDC_TOKEN_KEY is not set — sealed-token key generated per process; sessions will not survive restarts',
    )
  } else {
    const byteLen = Buffer.from(tokenKey, 'base64').length
    if (![16, 24, 32].includes(byteLen)) {
      errors.push(
        `NUXT_OIDC_TOKEN_KEY must base64-decode to a 16/24/32-byte AES key (got ${byteLen} bytes) — generate with \`openssl rand -base64 32\`. Do NOT lengthen it to pass a char check.`,
      )
    }
  }

  return { errors, warnings }
}

type NitroPluginFactory = (plugin: () => void) => unknown
const defineNitroPluginFn: NitroPluginFactory =
  (globalThis as unknown as { defineNitroPlugin?: NitroPluginFactory }).defineNitroPlugin ??
  ((p) => p)

let validated = false
export default defineNitroPluginFn(() => {
  if (validated) return
  validated = true
  const { errors, warnings } = validateAuthConfig(
    process.env,
    process.env.NODE_ENV === 'production',
  )
  for (const w of warnings) console.warn(`[auth-config] ${w}`)
  if (errors.length > 0) {
    const msg = errors.map((e) => `[auth-config] ${e}`).join('\n')
    console.error(msg)
    throw new Error(`Auth configuration invalid:\n${msg}`)
  }
})
