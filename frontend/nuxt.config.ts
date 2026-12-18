// https://nuxt.com/docs/api/configuration/nuxt-config
export default defineNuxtConfig({
  compatibilityDate: '2025-07-15',
  devtools: { enabled: true },

  // layers/identity and layers/dashboard are auto-extended once they exist
  // (Nuxt auto-discovers layers/*). shared is listed explicitly so it is the base.
  extends: ['./layers/shared'],

  modules: [
    'nuxt-oidc-auth',
    '@nuxt/ui',
    '@pinia/nuxt',
    '@vueuse/nuxt',
    '@nuxtjs/color-mode',
    '@nuxt/eslint',
  ],

  // Nuxt UI installs its web-font module by default (and fails to load now
  // that it is not a dependency). Barlow is self-hosted from public/fonts by
  // ledger.css's own @font-face rules, so there is nothing for it to provision.
  ui: { fonts: false },

  css: ['~/assets/css/main.css'],
  // Tailwind is NOT registered here: @nuxt/ui adds Tailwind's Vite plugin itself
  // on `vite:extend`, and registering the PostCSS plugin as well double-processes
  // every stylesheet.

  // Follow the OS color-scheme; users can override with the AppTopbar toggle.
  // Both light and dark are tuned in ledger.css.
  colorMode: { classSuffix: '', preference: 'system', fallback: 'light' },

  runtimeConfig: {
    apiGatewayUrl: process.env.NUXT_API_GATEWAY_URL || 'http://localhost:5120',
    // App origin (e.g. https://app.example.com) for the proxy CSRF check behind a
    // reverse proxy. Server-only (deliberately NOT runtimeConfig.public). Empty in
    // dev → falls back to the request origin.
    appOrigin: process.env.NUXT_APP_ORIGIN || '',
    public: {},
  },

  oidc: {
    defaultProvider: 'keycloak',
    providers: {
      keycloak: {
        baseUrl:
          process.env.NUXT_OIDC_PROVIDERS_KEYCLOAK_BASE_URL ||
          'https://auth.sadaqa.org.au/realms/talim.erp',
        clientId: process.env.NUXT_OIDC_PROVIDERS_KEYCLOAK_CLIENT_ID || 'erp-portal',
        // No committed fallback: supply NUXT_OIDC_PROVIDERS_KEYCLOAK_CLIENT_SECRET via frontend/.env (dev)
        // or the Container App secret (prod).
        clientSecret: process.env.NUXT_OIDC_PROVIDERS_KEYCLOAK_CLIENT_SECRET || '',
        redirectUri:
          process.env.NUXT_OIDC_PROVIDERS_KEYCLOAK_REDIRECT_URI ||
          'http://localhost:3000/auth/keycloak/callback',
        logoutRedirectUri:
          process.env.NUXT_OIDC_PROVIDERS_KEYCLOAK_LOGOUT_REDIRECT_URI || 'http://localhost:3000/',
        scope: ['openid', 'profile', 'email'],
        pkce: true,
        // MANDATORY: the proxy reads session.accessToken to attach Bearer; the
        // Keycloak preset only exposes the id token by default.
        exposeAccessToken: true,
        // Lets the SPA forward ?prompt=login after an explicit sign-out so a
        // different Google Workspace account can log in (see useAuth.logout).
        allowedClientAuthParameters: ['prompt'],
      },
    },
    session: {
      expirationCheck: true,
      automaticRefresh: true,
      maxAge: 60 * 60 * 24,
      cookie: { sameSite: 'lax', secure: process.env.NODE_ENV === 'production' },
    },
  },

  app: {
    pageTransition: { name: 'page', mode: 'out-in' },
    head: {
      title: 'Talim ERP',
      meta: [{ name: 'description', content: 'Talim ERP' }],
      link: [{ rel: 'icon', type: 'image/x-icon', href: '/favicon.ico' }],
    },
  },

  // Layers use the flat structure; the generated tsconfig.app.json only covers
  // layers/*/app/**, so inject the real paths for typecheck + IDE auto-imports.
  //
  // Anything absent from this list is INVISIBLE to `nuxi typecheck` while still
  // shipping — a dead import there rots silently. That is how the authorization
  // tests kept referencing a deleted `AccessGrants` type through a green
  // typecheck. Add a directory here whenever the layer structure grows one.
  //
  // Tests are included deliberately: @nuxt/test-utils contributes
  // `../tests/nuxt/**/*`, but this repo keeps them in tests/unit,
  // tests/integration (see vitest.config.ts) and layers/*/__tests__, so that
  // default glob matches nothing. `../tests/**/*` covers those plus helpers and
  // any directory added later, so a new test folder is never silently unchecked.
  hooks: {
    'prepare:types'({ tsConfig }) {
      tsConfig.include ??= []
      tsConfig.include.push(
        '../layers/*/components/**/*',
        '../layers/*/composables/**/*',
        '../layers/*/pages/**/*',
        '../layers/*/layouts/**/*',
        '../layers/*/middleware/**/*',
        '../layers/*/utils/**/*',
        '../layers/*/constants/**/*',
        '../layers/*/types/**/*',
        '../layers/*/theme/**/*',
        '../layers/*/stores/**/*',
        '../layers/*/plugins/**/*',
        '../layers/*/__tests__/**/*',
        '../tests/**/*',
        '../types/**/*',
      )
    },
  },

  routeRules: {
    '/_nuxt/**': { headers: { 'cache-control': 'public, max-age=31536000, immutable' } },
    '/**': { headers: { 'cache-control': 'no-cache' } },
  },

  nitro: {
    typescript: { tsConfig: { include: ['../types/**/*'] } },
  },
})
