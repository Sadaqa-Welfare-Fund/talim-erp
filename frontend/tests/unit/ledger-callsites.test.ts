import { readdirSync, readFileSync, statSync } from 'node:fs'
import { join, relative } from 'node:path'
import { describe, expect, it } from 'vitest'

/**
 * Ledger is square and flat, and sizes text on a scale. Radius and shadow
 * classes fight that, and an arbitrary size equal to a scale step hides the
 * step. A circle is allowed only where it is the meaning (a person, a status
 * or legend dot, a timeline marker), and then the element says so with
 * `ledger-round` — ledger.css squares every bare `rounded-full`.
 */
const root = join(__dirname, '..', '..')
const RADIUS = /\brounded(-[trblse]{1,2})?-(sm|md|lg|xl|2xl|3xl|\[)|\brounded(?=[\s"'`])/
const SHADOW = /\bshadow-/
const SCALE_STEP = /\btext-\[(11|12|14|16)px\]|\btext-\[(0\.6875|0\.75|0\.875|1)rem\]/
const FORBIDDEN = new RegExp([RADIUS, SHADOW, SCALE_STEP].map(r => r.source).join('|'))
const STYLE_FORBIDDEN = /border-radius:\s*(?![\s]|50%|9999px)|box-shadow:\s*(?![\s]|none)/

/** Every static `class="…"` attribute value in a template, with its line. */
function classAttrs(src: string): Array<{ value: string, line: number }> {
  return [...src.matchAll(/\sclass="([^"]*)"/g)].map(m => ({
    value: m[1] ?? '',
    line: src.slice(0, m.index).split('\n').length,
  }))
}

function vueFiles(dir: string): string[] {
  return readdirSync(dir).flatMap((e) => {
    const p = join(dir, e)
    if (statSync(p).isDirectory()) return e === 'node_modules' ? [] : vueFiles(p)
    return e.endsWith('.vue') ? [p] : []
  })
}

const files = () => ['app', 'layers'].flatMap(d => vueFiles(join(root, d)))

describe('Ledger call sites', () => {
  it('carry no radius, shadow or scale-step arbitrary text size', () => {
    const hits = files()
      .flatMap(f => readFileSync(f, 'utf8').split('\n')
        .map((l, i) => ({ f: relative(root, f), i: i + 1, l }))
        .filter(x => FORBIDDEN.test(x.l)))
      .map(x => `${x.f}:${x.i}`)
    expect(hits).toEqual([])
  })

  it('carry no literal radius or shadow inside <style> blocks', () => {
    const hits = files().flatMap((f) => {
      const src = readFileSync(f, 'utf8')
      const blocks = [...src.matchAll(/<style[^>]*>([\s\S]*?)<\/style>/g)].map(m => m[1] ?? '')
      return blocks.some(b => STYLE_FORBIDDEN.test(b)) ? [relative(root, f)] : []
    })
    expect(hits).toEqual([])
  })

  it('flags directional radii, bare rounded and rem-spelled scale steps', () => {
    for (const bad of ['rounded-t-xl', 'first:rounded-s-[6px]', 'class="rounded px-1"', 'text-[0.6875rem]', 'text-[1rem]', 'text-[12px]', 'shadow-sm']) {
      expect(FORBIDDEN.test(bad), bad).toBe(true)
    }
    for (const ok of ['rounded-full', 'rounded-none', 'text-[0.8125rem]', 'text-[13px]', 'ledger-round']) {
      expect(FORBIDDEN.test(ok), ok).toBe(false)
    }
  })

  it('draws a circle only on an element that says so with ledger-round', () => {
    const hits = files().flatMap((f) => {
      const src = readFileSync(f, 'utf8')
      return classAttrs(src)
        .filter(a => /\brounded-full\b/.test(a.value) && !/\bledger-round\b/.test(a.value))
        .map(a => `${relative(root, f)}:${a.line}`)
    })
    expect(hits).toEqual([])
  })

  it('never binds rounded-full dynamically, where the circle check cannot see it', () => {
    const hits = files()
      .flatMap(f => readFileSync(f, 'utf8').split('\n')
        .map((l, i) => ({ f: relative(root, f), i: i + 1, l }))
        .filter(x => /:class="[^"]*rounded-full/.test(x.l)))
      .map(x => `${x.f}:${x.i}`)
    expect(hits).toEqual([])
  })

  it('never prints white on primary-400/500, which is under 4.5:1', () => {
    const hits = files().flatMap((f) => {
      const src = readFileSync(f, 'utf8')
      return classAttrs(src)
        .filter(a => /(^|\s)bg-primary-(400|500)(\s|$)/.test(a.value) && /(^|\s)text-white(\s|$)/.test(a.value))
        .map(a => `${relative(root, f)}:${a.line}`)
    })
    expect(hits).toEqual([])
  })
})
