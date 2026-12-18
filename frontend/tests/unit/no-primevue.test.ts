import { readdirSync, readFileSync, statSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'

/**
 * The UI runs on Nuxt UI alone. PrimeVue's packages, its icon font and its
 * `--p-*` / `.p-*` theme hooks are gone; this guards against one creeping back
 * in through a dependency, an import or a copied class name.
 */
const root = join(__dirname, '..', '..')
const PRIME_PACKAGE = /^(primevue|primeicons|@primevue\/|@primeuix\/)/
const PRIME_SOURCE = /(from|module|import\()\s*['"](primevue|primeicons|@primevue\/|@primeuix\/)|\.p-[a-z]|--p-[a-z]|\bpi-[a-z]/

/**
 * Everything that ships or configures the app. `types/` is in the list because
 * an ambient `declare module 'primevue/…'` outlived the package there, unseen by
 * a scan of `app` and `layers` alone — and the import pattern above matches
 * `declare module` for the same reason.
 */
const SOURCE_DIRS = ['app', 'layers', 'server', 'types']
const ROOT_CONFIGS = ['nuxt.config.ts', 'vitest.config.ts', 'eslint.config.mjs']

function sourceFiles(dir: string): string[] {
  return readdirSync(dir).flatMap((entry) => {
    const path = join(dir, entry)
    if (statSync(path).isDirectory()) return sourceFiles(path)
    return /\.(vue|ts|css)$/.test(entry) ? [path] : []
  })
}

describe('PrimeVue removal', () => {
  it('declares no PrimeVue package', () => {
    const pkg = JSON.parse(readFileSync(join(root, 'package.json'), 'utf8'))
    const names = Object.keys({ ...pkg.dependencies, ...pkg.devDependencies })
    expect(names.filter(n => PRIME_PACKAGE.test(n))).toEqual([])
  })

  it('leaves no PrimeVue import, class, token or icon in source, types or config', () => {
    const hits = [
      ...SOURCE_DIRS.flatMap(dir => sourceFiles(join(root, dir))),
      ...ROOT_CONFIGS.map(file => join(root, file)),
    ]
      .filter(file => PRIME_SOURCE.test(readFileSync(file, 'utf8')))
      .map(file => file.slice(root.length + 1))
    expect(hits).toEqual([])
  })

  it('does not list PrimeVue in the documented stack', () => {
    expect(readFileSync(join(root, 'README.md'), 'utf8')).not.toMatch(/primevue/i)
  })
})
