import { readdirSync, readFileSync, statSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'
import lucide from '@iconify-json/lucide/icons.json'
import tabler from '@iconify-json/tabler/icons.json'

/**
 * An Iconify name that does not exist renders NOTHING — no error, no fallback
 * glyph, just an empty square of space. This test is the only thing standing
 * between a typo and a silently blank button, so it checks every name the
 * source uses against the collections actually installed.
 */
const collections: Record<string, { icons: Record<string, unknown>, aliases?: Record<string, unknown> }> = {
  lucide,
  tabler,
}

function exists(name: string): boolean {
  const m = name.match(/^i-(lucide|tabler)-(.+)$/)
  if (!m) return false
  const set = collections[m[1]!]!
  return m[2]! in set.icons || m[2]! in (set.aliases ?? {})
}

function sourceFiles(dir: string, out: string[] = []): string[] {
  for (const entry of readdirSync(dir)) {
    if (entry === 'node_modules' || entry === '__tests__' || entry.startsWith('.')) continue
    const path = join(dir, entry)
    if (statSync(path).isDirectory()) sourceFiles(path, out)
    else if (/\.(vue|ts)$/.test(entry)) out.push(path)
  }
  return out
}

describe('icon names', () => {
  it('uses only icons that exist anywhere in the source', () => {
    const used = new Set<string>()
    for (const file of [...sourceFiles('app'), ...sourceFiles('layers')]) {
      for (const m of readFileSync(file, 'utf8').matchAll(/i-(?:lucide|tabler)-[a-z0-9-]+/g)) used.add(m[0])
    }
    expect([...used].filter((n) => !exists(n))).toEqual([])
  })

  it('rejects a name that does not exist', () => {
    expect(exists('i-lucide-definitely-not-an-icon')).toBe(false)
  })
})
