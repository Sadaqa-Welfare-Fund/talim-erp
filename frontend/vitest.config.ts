import { defineVitestConfig } from '@nuxt/test-utils/config'

export default defineVitestConfig({
  test: {
    environment: 'happy-dom',
    include: [
      'tests/unit/**/*.test.ts',
      'tests/integration/**/*.test.ts',
      'layers/**/__tests__/**/*.{test,spec}.ts',
    ],
    exclude: ['tests/e2e/**', 'node_modules/**'],
    // Stubs Nuxt Icon's <Icon>/<UIcon> and Nuxt UI's <UTooltip> globally —
    // see tests/helpers/stub-icon.ts and stub-tooltip.ts for why.
    setupFiles: ['./tests/helpers/stub-icon.ts', './tests/helpers/stub-tooltip.ts'],
    // The first mountSuspended in a nuxt-environment file boots a whole Nuxt
    // app (~3s with @nuxt/ui's module graph). Under full-suite parallelism
    // that boot alone can pass Vitest's 5s default, failing tests that pass
    // on their own. 15s leaves headroom without hiding a genuinely hung test.
    testTimeout: 15000,
    // The same Nuxt boot the comment above describes happens inside a
    // `beforeAll` HOOK (`@nuxt/test-utils`'s `setupNuxt()`), so it is bound by
    // `hookTimeout`, not `testTimeout` — left at Vitest's 10s default, that
    // boot alone can trip it under load. Same 15s headroom, same reason.
    hookTimeout: 15000,
    environmentOptions: { nuxt: { domEnvironment: 'happy-dom' } },
  },
})
