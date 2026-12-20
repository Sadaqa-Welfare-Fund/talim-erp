import { defineNitroPlugin, useStorage } from 'nitropack/runtime'
import redisDriver from 'unstorage/drivers/redis'

/**
 * Back nuxt-oidc-auth's server session store with Redis when NUXT_REDIS_* is set
 * (injected by the .NET Aspire host in prod). Without it, multi-replica deploys
 * lose sessions and loop through Keycloak. Dev keeps the in-memory driver.
 */
export default defineNitroPlugin(() => {
  const host = process.env.NUXT_REDIS_HOST
  const password = process.env.NUXT_REDIS_PASSWORD
  if (!host || !password) return
  useStorage().mount(
    'oidc',
    redisDriver({
      base: 'oidc',
      host,
      port: Number(process.env.NUXT_REDIS_PORT || 6380),
      password,
      tls: {},
    }),
  )
})
