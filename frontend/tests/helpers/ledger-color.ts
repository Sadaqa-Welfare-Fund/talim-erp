import { readFileSync } from 'node:fs'
import { join } from 'node:path'

/**
 * Resolves the Ledger colour tokens the way the browser does, so a test can
 * measure a contrast ratio against what actually paints.
 *
 * It reads the unlayered custom properties declared on `:root` (and, for
 * dark, `:root.dark` / `.dark`) in ledger.css, ledger-ui.css and main.css in
 * import order — the last author wins — and evaluates the three colour forms
 * those files use: `#hex`, `oklch(L C H)` and `color-mix(in oklab, A P%, B)`.
 * Enough for the Ledger files; not a general CSS engine.
 */

const root = join(__dirname, '..', '..')
const read = (p: string) => readFileSync(join(root, p), 'utf8')

type Rgb = [number, number, number]
type Lab = [number, number, number]

const stripComments = (css: string) => css.replace(/\/\*[\s\S]*?\*\//g, '')

/** Top-level rule blocks as `[selector, body]`, ignoring @layer/@theme bodies. */
function blocks(css: string): Array<[string, string]> {
  const out: Array<[string, string]> = []
  const src = stripComments(css)
  let depth = 0
  let start = 0
  let selector = ''
  for (let i = 0; i < src.length; i++) {
    const ch = src[i]
    if (ch === '{') {
      if (depth === 0) {
        selector = src.slice(start, i).trim()
        start = i + 1
      }
      depth++
    }
    else if (ch === '}') {
      depth--
      if (depth === 0) {
        out.push([selector, src.slice(start, i)])
        start = i + 1
      }
    }
    else if (ch === ';' && depth === 0) {
      start = i + 1
    }
  }
  return out
}

function declarations(body: string): Array<[string, string]> {
  return [...body.matchAll(/(--[\w-]+)\s*:\s*([^;]+);/g)].map(m => [m[1]!, m[2]!.trim()])
}

const LIGHT = new Set([':root', ':root, :host', '.light, :root, :host'])
const DARK = new Set([':root.dark', '.dark'])

/** Nuxt UI's default `ui.colors`, overridden by the `colors` block in app.config.ts. */
function uiColors(): Record<string, string> {
  const colors: Record<string, string> = {
    primary: 'green', secondary: 'blue', success: 'green', info: 'blue',
    warning: 'yellow', error: 'red', neutral: 'slate',
  }
  const block = /colors:\s*\{([^}]*)\}/.exec(read('app/app.config.ts'))?.[1] ?? ''
  for (const m of block.matchAll(/(\w+):\s*'([\w-]+)'/g)) colors[m[1]!] = m[2]!
  return colors
}

/**
 * What Nuxt UI's colors plugin declares (runtime/plugins/colors.js), inside
 * `@layer theme` in a head <style>: each `ui.colors` key's ramp pointed at
 * `--color-<ramp>-*`, and `--ui-<color>` at step 500 (light) / 400 (dark).
 */
function pluginVars(scheme: 'light' | 'dark'): Array<[string, string]> {
  const out: Array<[string, string]> = []
  for (const [key, ramp] of Object.entries(uiColors())) {
    for (const s of [50, 100, 200, 300, 400, 500, 600, 700, 800, 900, 950]) {
      out.push([`--ui-color-${key}-${s}`, `var(--color-${ramp === 'neutral' ? 'old-neutral' : ramp}-${s})`])
    }
    if (key !== 'neutral') out.push([`--ui-${key}`, `var(--ui-color-${key}-${scheme === 'dark' ? 400 : 500})`])
  }
  return out
}

/**
 * The effective custom properties for a scheme, in cascade order: first the
 * `@layer theme` authors — Nuxt UI's colors plugin and ledger-ui.css, whose
 * relative order depends on where the head <style> lands, so `pluginLast`
 * picks it — then the unlayered ledger.css and main.css, which beat any layer.
 */
export function ledgerVars(scheme: 'light' | 'dark', { pluginLast = false } = {}): Map<string, string> {
  const vars = new Map<string, string>()
  const apply = (css: string, sel: Set<string>) => {
    for (const [selector, body] of blocks(css)) {
      const norm = selector.replace(/\s+/g, ' ')
      if (sel.has(norm)) for (const [k, v] of declarations(body)) vars.set(k, v)
    }
  }
  const layered = blocks(read('app/assets/css/ledger-ui.css'))
    .filter(([s]) => s === '@layer theme')
    .map(([, b]) => b)
    .join('\n')
  const applyLayered = () => {
    apply(layered, LIGHT)
    if (scheme === 'dark') apply(layered, DARK)
  }
  const applyPlugin = () => {
    for (const [k, v] of pluginVars(scheme)) vars.set(k, v)
  }
  if (pluginLast) {
    applyLayered()
    applyPlugin()
  }
  else {
    applyPlugin()
    applyLayered()
  }
  const unlayered = ['app/assets/css/ledger.css', 'app/assets/css/main.css'].map(read).join('\n')
  apply(unlayered, LIGHT)
  if (scheme === 'dark') apply(unlayered, DARK)
  return vars
}

/** Every declaration of `name` at top-level `:root`, in source order. */
export function rootDeclarations(name: string): string[] {
  const css = ['app/assets/css/ledger.css', 'app/assets/css/main.css'].map(read).join('\n')
  return blocks(css)
    .filter(([s]) => s.replace(/\s+/g, ' ') === ':root')
    .flatMap(([, b]) => declarations(b).filter(([k]) => k === name).map(([, v]) => v))
}

// ── colour maths ────────────────────────────────────────────────────────────

const toLinear = (c: number) => (c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4)
const toGamma = (c: number) => (c <= 0.0031308 ? 12.92 * c : 1.055 * c ** (1 / 2.4) - 0.055)
const clamp = (c: number) => Math.min(1, Math.max(0, c))

function hexToRgb(hex: string): Rgb {
  let h = hex.replace('#', '')
  if (h.length === 3) h = h.split('').map(c => c + c).join('')
  return [0, 2, 4].map(i => parseInt(h.slice(i, i + 2), 16) / 255) as Rgb
}

function rgbToOklab([r, g, b]: Rgb): Lab {
  const [lr, lg, lb] = [r, g, b].map(toLinear) as Rgb
  const l = Math.cbrt(0.4122214708 * lr + 0.5363325363 * lg + 0.0514459929 * lb)
  const m = Math.cbrt(0.2119034982 * lr + 0.6806995451 * lg + 0.1073969566 * lb)
  const s = Math.cbrt(0.0883024619 * lr + 0.2817188376 * lg + 0.6299787005 * lb)
  return [
    0.2104542553 * l + 0.793617785 * m - 0.0040720468 * s,
    1.9779984951 * l - 2.428592205 * m + 0.4505937099 * s,
    0.0259040371 * l + 0.7827717662 * m - 0.808675766 * s,
  ]
}

function oklabToRgb([L, a, b]: Lab): Rgb {
  const l = (L + 0.3963377774 * a + 0.2158037573 * b) ** 3
  const m = (L - 0.1055613458 * a - 0.0638541728 * b) ** 3
  const s = (L - 0.0894841775 * a - 1.291485548 * b) ** 3
  return [
    4.0767416621 * l - 3.3077115913 * m + 0.2309699292 * s,
    -1.2684380046 * l + 2.6097574011 * m - 0.3413193965 * s,
    -0.0041960863 * l - 0.7034186147 * m + 1.707614701 * s,
  ].map(c => clamp(toGamma(c))) as Rgb
}

/** Evaluates a Ledger colour expression to sRGB, resolving var() through `vars`. */
export function resolve(expr: string, vars: Map<string, string>, depth = 0): Rgb {
  if (depth > 20) throw new Error(`var cycle at ${expr}`)
  const e = expr.trim()
  const v = /^var\((--[\w-]+)(?:,\s*(.+))?\)$/.exec(e)
  if (v) {
    const val = vars.get(v[1]!) ?? v[2]
    if (!val) throw new Error(`undefined ${v[1]}`)
    return resolve(val, vars, depth + 1)
  }
  if (e.startsWith('#')) return hexToRgb(e)
  const ok = /^oklch\(\s*([\d.]+)\s+([\d.]+)\s+([\d.]+)\s*\)$/.exec(e)
  if (ok) {
    const [L, C, H] = [Number(ok[1]), Number(ok[2]), Number(ok[3])]
    const rad = (H * Math.PI) / 180
    return oklabToRgb([L, C * Math.cos(rad), C * Math.sin(rad)])
  }
  const mix = /^color-mix\(in oklab,\s*(.+?)\s+([\d.]+)%,\s*(.+)\)$/.exec(e)
  if (mix) {
    const p = Number(mix[2]) / 100
    const a = rgbToOklab(resolve(mix[1]!, vars, depth + 1))
    const b = rgbToOklab(resolve(mix[3]!, vars, depth + 1))
    return oklabToRgb([0, 1, 2].map(i => a[i]! * p + b[i]! * (1 - p)) as Lab)
  }
  throw new Error(`cannot resolve ${e}`)
}

/** Alpha-composites `fg` at `alpha` over `bg` (sRGB, as browsers blend). */
export function over(fg: Rgb, alpha: number, bg: Rgb): Rgb {
  return [0, 1, 2].map(i => fg[i]! * alpha + bg[i]! * (1 - alpha)) as Rgb
}

const luminance = (rgb: Rgb) => {
  const [r, g, b] = rgb.map(toLinear) as Rgb
  return 0.2126 * r + 0.7152 * g + 0.0722 * b
}

/** WCAG 2.x contrast ratio. */
export function contrast(a: Rgb, b: Rgb): number {
  const [x, y] = [luminance(a), luminance(b)].sort((p, q) => q - p) as [number, number]
  return (x + 0.05) / (y + 0.05)
}

/** OKLCH hue in degrees, for keeping hues apart. */
export function hue(rgb: Rgb): number {
  const [, a, b] = rgbToOklab(rgb)
  return ((Math.atan2(b, a) * 180) / Math.PI + 360) % 360
}

export const toHex = (rgb: Rgb) =>
  `#${rgb.map(c => Math.round(c * 255).toString(16).padStart(2, '0')).join('')}`

/**
 * The value of `prop` in the last top-level main.css rule whose selector
 * contains `selector` — for the talim-divergence rules that are not tokens.
 */
export function mainRule(selector: string, prop: string): string | undefined {
  return blocks(read('app/assets/css/main.css'))
    .filter(([s]) => s.includes(selector))
    .flatMap(([, b]) => [...b.matchAll(/([\w-]+)\s*:\s*([^;]+);/g)])
    .filter(m => m[1] === prop)
    .map(m => m[2]!.trim())
    .at(-1)
}

/** The colour inside a `box-shadow` such as `inset 3px 0 0 var(--ledger-focus)`. */
export const shadowColor = (shadow: string) => /(var\([^)]+\)|#[0-9a-f]{3,8})\s*$/i.exec(shadow)?.[1]
