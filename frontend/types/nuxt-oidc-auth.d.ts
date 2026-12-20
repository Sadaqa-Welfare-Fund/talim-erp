// Type shim for nuxt-oidc-auth subpath imports. Delete if a future version's
// export map resolves under the project's moduleResolution (Task 3 Step 1).
interface NuxtOidcAuthUserSession {
  accessToken?: string
  idToken?: string
  user?: unknown
  claims?: Record<string, unknown>
}
interface NuxtOidcAuthSessionExports {
  getUserSession: (event: import('h3').H3Event) => Promise<NuxtOidcAuthUserSession | null>
  refreshUserSession: (event: import('h3').H3Event) => Promise<NuxtOidcAuthUserSession | null>
  sessionHooks: {
    hook: (
      name: 'fetch' | 'refresh' | 'clear',
      handler: (
        session: NuxtOidcAuthUserSession,
        event?: import('h3').H3Event,
      ) => void | Promise<void>,
    ) => void
  }
}
declare module 'nuxt-oidc-auth/runtime/server/utils/session' {
  const e: NuxtOidcAuthSessionExports
  export = e
  export const getUserSession: NuxtOidcAuthSessionExports['getUserSession']
  export const refreshUserSession: NuxtOidcAuthSessionExports['refreshUserSession']
  export const sessionHooks: NuxtOidcAuthSessionExports['sessionHooks']
}
declare module 'nuxt-oidc-auth/runtime/server/utils/session.js' {
  const e: NuxtOidcAuthSessionExports
  export = e
  export const getUserSession: NuxtOidcAuthSessionExports['getUserSession']
  export const refreshUserSession: NuxtOidcAuthSessionExports['refreshUserSession']
  export const sessionHooks: NuxtOidcAuthSessionExports['sessionHooks']
}
