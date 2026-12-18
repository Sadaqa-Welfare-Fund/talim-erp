import { describe, expect, it } from 'vitest'
import { validateAuthConfig } from '~~/server/plugins/validate-auth-config'

const goodKey = Buffer.alloc(32).toString('base64') // 32-byte AES key
const goodSecret = 'x'.repeat(48)

function baseEnv(over: Record<string, string | undefined> = {}) {
  return {
    NUXT_API_GATEWAY_URL: 'http://localhost:5120',
    NUXT_OIDC_PROVIDERS_KEYCLOAK_CLIENT_SECRET: 'shh',
    NUXT_OIDC_SESSION_SECRET: goodSecret,
    NUXT_OIDC_AUTH_SESSION_SECRET: goodSecret,
    NUXT_OIDC_TOKEN_KEY: goodKey,
    ...over,
  }
}

describe('validateAuthConfig', () => {
  it('valid config → no errors, no warnings', () => {
    const r = validateAuthConfig(baseEnv(), true)
    expect(r.errors).toEqual([])
    expect(r.warnings).toEqual([])
  })
  it('missing values in prod → errors; in dev → warnings', () => {
    const env = baseEnv({ NUXT_OIDC_PROVIDERS_KEYCLOAK_CLIENT_SECRET: undefined })
    expect(validateAuthConfig(env, true).errors.some((e) => e.includes('CLIENT_SECRET'))).toBe(true)
    expect(validateAuthConfig(env, false).warnings.some((w) => w.includes('CLIENT_SECRET'))).toBe(
      true,
    )
  })
  it('invalid gateway URL → error', () => {
    expect(
      validateAuthConfig(baseEnv({ NUXT_API_GATEWAY_URL: 'not a url' }), true).errors.length,
    ).toBeGreaterThan(0)
  })
  it('short session secret → error', () => {
    expect(
      validateAuthConfig(baseEnv({ NUXT_OIDC_SESSION_SECRET: 'short' }), true).errors.some((e) =>
        e.includes('SESSION_SECRET'),
      ),
    ).toBe(true)
  })
  it('token key that is a long string (wrong byte length) → error', () => {
    expect(
      validateAuthConfig(baseEnv({ NUXT_OIDC_TOKEN_KEY: 'x'.repeat(64) }), true).errors.some((e) =>
        e.includes('TOKEN_KEY'),
      ),
    ).toBe(true)
  })
})
