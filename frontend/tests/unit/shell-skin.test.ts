import { readFileSync, readdirSync, statSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'

/**
 * Sadaqa is a different app with the same brand as sadaqa. It keeps its own
 * shell (AppShell / AppSidebar / AppTopbar) but wears sadaqa's shell skin:
 * ledger.css draws the deep green rail on `.app-rail` and the desk-coloured
 * top bar on `.app-topbar`, keying the active item off `.nav-item`. Dropping
 * one of those hooks silently returns the shell to a plain sheet.
 */
const root = join(__dirname, '..', '..')
const read = (p: string) => readFileSync(join(root, p), 'utf8')

describe('shell skin', () => {
  it('the sidebar is the Ledger rail', () => {
    const src = read('layers/shared/components/AppSidebar.vue')
    expect(src).toMatch(/<aside[\s\S]*?class="[^"]*\bapp-rail\b/)
  })

  it('every sidebar link is a rail nav item', () => {
    const src = read('layers/shared/components/AppSidebar.vue')
    const links = src.match(/<NuxtLink[\s\S]*?>/g) ?? []
    expect(links.length).toBeGreaterThan(0)
    for (const link of links) expect(link).toMatch(/\bnav-item\b/)
  })

  it('marks the active item like talim: a filled block, no accent bar, no weight change', () => {
    const src = read('layers/shared/components/AppSidebar.vue')
    // sadaqa's rail carries no vertical accent bar on the active item …
    expect(src).not.toMatch(/w-\[3px\][^"]*bg-primary/)
    // … and keeps one weight for every item, so selecting does not reflow the label.
    const links = src.match(/<NuxtLink[\s\S]*?<\/NuxtLink>/g) ?? []
    expect(links.length).toBeGreaterThan(0)
    for (const link of links) expect(link).not.toMatch(/font-(semibold|light|bold)\b/)
  })

  // AppActionBar teleports a page's main actions here below `md`. Without the
  // dock they silently stay inline at the top of the page.
  it('docks page actions at the bottom on a phone, taking no room when empty', () => {
    const src = read('layers/shared/components/AppShell.vue')
    const bar = src.match(/<div[^>]*\bid="app-action-bar"[^>]*>/)?.[0] ?? ''
    expect(bar).not.toBe('')
    expect(bar).toMatch(/\bempty:hidden\b/)
    expect(bar).toMatch(/\bmd:hidden\b/)
  })

  it('the top bar is the Ledger top bar', () => {
    const src = read('layers/shared/components/AppTopbar.vue')
    expect(src).toMatch(/<header[\s\S]*?class="[^"]*\bapp-topbar\b/)
  })

  it('top-bar icon controls are bare icons like talim: ghost UButtons, no framed box', () => {
    for (const file of ['layers/shared/components/AppTopbar.vue', 'layers/notifications/components/NotificationBell.vue']) {
      const tpl = read(file).split('<template>')[1] ?? ''
      // The framed 36px box (a surface border round the icon) is sadaqa's old idiom.
      expect(tpl, file).not.toMatch(/grid h-9 w-9 place-items-center border/)
      expect(tpl, file).toMatch(/<UButton[\s\S]*?variant="ghost"/)
    }
  })

  it('groups theme then notifications tightly, as talim does', () => {
    const tpl = read('layers/shared/components/AppTopbar.vue').split('<template>')[1] ?? ''
    const group = tpl.match(/<div class="flex items-center gap-1">([\s\S]*?)\n {4}<\/div>/)
    expect(group, 'a gap-1 group holds the icon controls').not.toBeNull()
    const inner = group![1]!
    expect(inner.indexOf('i-lucide-moon')).toBeGreaterThan(-1)
    expect(inner.indexOf('i-lucide-moon')).toBeLessThan(inner.indexOf('<NotificationBell'))
  })

  it('top-bar icons use talim\'s size: a 28px square with a 16px icon', () => {
    for (const file of ['layers/shared/components/AppTopbar.vue', 'layers/notifications/components/NotificationBell.vue']) {
      const tpl = read(file).split('<template>')[1] ?? ''
      // No border: sadaqa's buttons carry a 1px transparent one, which would squeeze the icon to 14px.
      expect(tpl, file).toMatch(/size-7 p-1\.5 border-0/)
      expect(tpl, file).toMatch(/<UIcon[^>]*class="size-4"/)
    }
  })

  it('section labels read on the rail: talim renders them as <p>, not the <div> ledger.css targets', () => {
    expect(read('app/assets/css/main.css')).toMatch(/:root \.app-rail nav > p\s*\{[^}]*color:/)
  })

  it('the auth layout sits on the Ledger desk, as talim\'s does — no navy gradient', () => {
    const src = read('app/layouts/auth.vue')
    expect(src).toMatch(/class="[^"]*\bbg-surface-50\b[^"]*\bdark:bg-surface-900\b/)
    expect(src).not.toMatch(/gradient|#[0-9a-fA-F]{6}/)
  })

  it('a card is a sheet in dark mode, never the desk colour', () => {
    // bg-surface-0 is the light sheet; pairing it with dark:bg-surface-900 (the
    // dark desk) makes the card vanish into the page in dark mode.
    const vue = (dir: string): string[] => readdirSync(dir).flatMap((e) => {
      const p = join(dir, e)
      if (statSync(p).isDirectory()) return e === 'node_modules' ? [] : vue(p)
      return e.endsWith('.vue') ? [p] : []
    })
    const offenders = ['app', 'layers'].flatMap(d => vue(join(root, d)))
      .filter(f => !f.endsWith('AppTopbar.vue'))
      .filter(f => /class="[^"]*\bbg-surface-0\b[^"]*\bdark:bg-surface-900\b/.test(readFileSync(f, 'utf8')))
    expect(offenders).toEqual([])
  })

  it('ledger.css no longer marks the rail and top bar inert in talim', () => {
    expect(read('app/assets/css/ledger.css')).not.toMatch(/INERT IN TALIM: `\.app-rail`/)
  })
})
