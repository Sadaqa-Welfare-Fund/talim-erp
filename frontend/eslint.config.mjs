// @ts-check
import withNuxt from './.nuxt/eslint.config.mjs'

export default withNuxt(
  {
    ignores: ['dist/**', '.output/**', '.nuxt/**'],
  },
  {
    // Tests intentionally place vi.mock() before the imports they mock, so the
    // import-after-statement is by design here.
    files: ['**/*.test.ts'],
    rules: { 'import/first': 'off' },
  },
)
