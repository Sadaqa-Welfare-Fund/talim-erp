import { existsSync, readFileSync, readdirSync, statSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'

/**
 * The Ledger stylesheets theme Nuxt UI through its semantic tokens. A colour,
 * radius or shadow hard-coded in app.config.ts would beat those tokens, so a
 * change to the ramps in ledger.css would stop reaching that control:
 * app.config.ts carries structure only, and names colour only through Nuxt
 * UI's semantic utilities (`border-default`, `text-muted`, `bg-elevated`, …).
 */
const root = join(__dirname, '..', '..')
const read = (p: string) => readFileSync(join(root, p), 'utf8')

function files(dir: string, ext: RegExp): string[] {
  return readdirSync(dir).flatMap((e) => {
    const p = join(dir, e)
    if (statSync(p).isDirectory()) return e === 'node_modules' ? [] : files(p, ext)
    return ext.test(e) ? [p] : []
  })
}

describe('Ledger theme', () => {
  it('keeps colours, radii and shadows out of app.config.ts', () => {
    const src = read('app/app.config.ts')
    const hits = src.split('\n').filter(l =>
      /#[0-9a-fA-F]{3,8}\b|rgba?\(|oklch\(|color-mix\(|\brounded(-|\b)|\bshadow(-|\b)|\bring-(?!0\b)/.test(l)
      && !l.trim().startsWith('//') && !l.trim().startsWith('*'))
    expect(hits).toEqual([])
  })

  // A Tailwind palette utility (`bg-primary-600`, `text-white`, `border-surface-200`)
  // is as much a hard-coded colour as a hex: it names a ramp step, not a role.
  // Semantic utilities (`border-default`, `text-muted`, `bg-elevated`,
  // `border-l-error`) stay allowed: they read the --ui-* tokens ledger-ui.css sets.
  const PALETTE_UTILITY
    = /\b(bg|text|border|divide|outline|placeholder|fill|stroke|ring)-(primary|surface|neutral|white|black|[a-z]+-\d{2,3})\b/
  const paletteHits = (src: string) => src.split('\n').filter(l =>
    PALETTE_UTILITY.test(l) && !l.trim().startsWith('//') && !l.trim().startsWith('*'))

  it('flags a Tailwind palette utility as a colour', () => {
    const sample = [
      `  root: 'p-3 bg-primary-600',`,
      `  icon: 'text-white',`,
      `  base: 'border border-surface-200',`,
      `  item: 'data-highlighted:text-primary',`,
      `  base: 'border border-default text-muted bg-elevated',`,
      `  root: 'border-l-4 border-l-error',`,
    ].join('\n')
    expect(paletteHits(sample)).toEqual([
      `  root: 'p-3 bg-primary-600',`,
      `  icon: 'text-white',`,
      `  base: 'border border-surface-200',`,
      `  item: 'data-highlighted:text-primary',`,
    ])
  })

  it('names no Tailwind palette colour in app.config.ts', () => {
    expect(paletteHits(read('app/app.config.ts'))).toEqual([])
  })

  it('ships the Ledger stylesheets and Barlow, and no longer the talim adapter', () => {
    expect(existsSync(join(root, 'app/assets/css/ledger.css'))).toBe(true)
    expect(existsSync(join(root, 'app/assets/css/ledger-ui.css'))).toBe(true)
    expect(existsSync(join(root, 'app/assets/css/talim-ui.css'))).toBe(false)
    expect(existsSync(join(root, 'public/fonts/barlow-400-latin.woff2'))).toBe(true)
    expect(read('app/assets/css/main.css')).toMatch(/@import '\.\/ledger\.css';[\s\S]*@import '\.\/ledger-ui\.css';/)
  })

  it('drops Plus Jakarta Sans and @nuxt/fonts', () => {
    const pkg = JSON.parse(read('package.json'))
    expect(Object.keys({ ...pkg.dependencies, ...pkg.devDependencies })).not.toContain('@nuxt/fonts')
    const offenders = [...files(join(root, 'app'), /\.(vue|ts|css)$/), join(root, 'nuxt.config.ts')]
      .filter(f => /Plus Jakarta|talim-ui\.css|@nuxt\/fonts/.test(readFileSync(f, 'utf8')))
    expect(offenders).toEqual([])
  })

  it('never switches the brand ramp: Talim ERP is one talim module, printed in green', () => {
    const offenders = ['app', 'layers'].flatMap(d => files(join(root, d), /\.(vue|ts)$/))
      .filter(f => /data-brand['"]?\s*[:=]|setAttribute\(['"]data-brand/.test(readFileSync(f, 'utf8')))
    expect(offenders).toEqual([])
  })

  it('edges every floating surface: a rule plus the one sanctioned lift', async () => {
    // ledger.css zeroes Tailwind shadows, and a ring is a box-shadow, so Nuxt UI's
    // default overlay ring disappears with them; a floating surface over a white
    // sheet then has no edge at all. Each overlay draws a rule and .ledger-overlay.
    const { default: config } = await import('../../app/app.config')
    const ui = (config as { ui: Record<string, { slots?: Record<string, string> }> }).ui
    const surfaces: Array<[string, string]> = [
      ['popover', 'content'], ['dropdownMenu', 'content'], ['select', 'content'],
      ['selectMenu', 'content'], ['inputMenu', 'content'], ['tooltip', 'content'],
      ['toast', 'root'], ['modal', 'content'],
    ]
    for (const [name, slot] of surfaces) {
      const content = ui[name]?.slots?.[slot] ?? ''
      expect(content, name).toMatch(/\bledger-overlay\b/)
      expect(content, name).toMatch(/\bborder\b/)
    }
  })

  it('marks a toast\'s severity with a left rule in its semantic colour', async () => {
    // With the ring gone a toast's only severity cue was a small icon; the rule
    // restores it at the edge, in the --ui-<color> token, not a stock palette.
    const { default: config } = await import('../../app/app.config')
    const toast = (config as { ui: { toast: { variants?: { color?: Record<string, { root?: string }> } } } }).ui.toast
    const colors = toast.variants?.color ?? {}
    for (const [c, token] of [['primary', 'primary'], ['success', 'success'], ['info', 'info'], ['warning', 'warning'], ['error', 'error'], ['neutral', 'inverted']]) {
      expect(colors[c!]?.root, c).toMatch(new RegExp(`\\bborder-l-4\\b.*\\bborder-l-${token}\\b`))
    }
  })

  it('lays modals over an ink scrim, the same one AppConfirmDialog uses', async () => {
    const { default: config } = await import('../../app/app.config')
    const modal = (config as { ui: { modal: { variants?: { overlay?: { true?: { overlay?: string } } } } } }).ui.modal
    expect(modal.variants?.overlay?.true?.overlay).toMatch(/\bledger-scrim\b/)
    expect(read('layers/shared/components/AppConfirmDialog.vue')).toMatch(/overlay: '[^']*\bledger-scrim\b/)
    expect(read('app/assets/css/main.css')).toMatch(/\.ledger-scrim\s*\{[^}]*background-color:\s*var\(--ledger-scrim\)/)
  })

  it('carries none of the talim-only chrome hooks ledger.css still styles (inert here)', () => {
    // ledger.css is copied, not synced: its talim-only rules stay, marked inert.
    // A sadaqa element taking one of these names would pick up sadaqa's chrome.
    // `.app-rail` / `.app-topbar` are deliberately worn by AppSidebar / AppTopbar
    // (same brand as sadaqa, own shell) — see tests/unit/shell-skin.test.ts.
    const HOOKS = /\b(app-card(-label)?|app-page-head(-title)?|app-empty(-icon|-title)?|app-filterbar|module-tile|tile-arrow|gallery-block-preview)\b/
    const offenders = ['app', 'layers'].flatMap(d => files(join(root, d), /\.(vue|ts)$/))
      .filter(f => !f.includes('__tests__') && HOOKS.test(readFileSync(f, 'utf8')))
    expect(offenders).toEqual([])
    expect(read('app/assets/css/ledger.css').match(/INERT IN TALIM/g)?.length ?? 0).toBeGreaterThanOrEqual(4)
  })

  it('prints the tab card as a sheet, not a bordered hole in the desk', async () => {
    // The tab strip and its panels are one card on the detail pages. Without a
    // background the card took the desk colour and only the panel's own cards
    // turned white, so an empty panel read as text floating on the desk.
    const { default: config } = await import('../../app/app.config')
    const tabs = (config as { ui: { tabs: { slots: { root: string } } } }).ui.tabs
    expect(tabs.slots.root).toMatch(/\bbg-default\b/)
  })

  it('still stamps app-invalid on invalid fields', () => {
    expect(read('app/app.config.ts')).toContain('app-invalid')
  })
})
