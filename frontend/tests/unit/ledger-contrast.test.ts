import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'
import { contrast, ledgerVars, mainRule, over, resolve, shadowColor } from '../helpers/ledger-color'

/**
 * Contrast of the talim-divergence fixes, measured on the tokens the browser
 * resolves (light and dark). WCAG 2.2: 4.5:1 for a label, 3:1 for the parts of
 * a control or a state indicator (1.4.11).
 */
const root = join(__dirname, '..', '..')
const read = (p: string) => readFileSync(join(root, p), 'utf8')
const schemes = { light: ledgerVars('light'), dark: ledgerVars('dark') }
const sheet = (s: 'light' | 'dark') => resolve('var(--ledger-sheet)', schemes[s])

describe.each(['light', 'dark'] as const)('Ledger contrast (%s)', (scheme) => {
  const vars = schemes[scheme]

  it('prints a label on the solid primary fill at 4.5:1 or more', () => {
    const fill = resolve('var(--ui-primary)', vars)
    const label = resolve('var(--ui-text-inverted)', vars)
    expect(contrast(fill, label)).toBeGreaterThanOrEqual(4.5)
  })

  it('keeps a hovered solid primary button label at 4.5:1 or more', () => {
    // Nuxt UI lightens a solid button on hover with `hover:bg-primary/75`, which
    // drops white on primary-700 to 4.2:1; main.css re-states that utility denser.
    const hover = mainRule('.hover\\:bg-primary\\/75:hover', 'background-color') ?? ''
    const m = /^color-mix\(in oklab, var\(--ui-primary\) (\d+)%, transparent\)$/.exec(hover)
    expect(m, 'main.css re-states the solid primary hover').not.toBeNull()
    const fill = over(resolve('var(--ui-primary)', vars), Number(m![1]) / 100, sheet(scheme))
    expect(contrast(fill, resolve('var(--ui-text-inverted)', vars))).toBeGreaterThanOrEqual(4.5)
  })

  it('prints the active page (soft primary) at 4.5:1 or more', () => {
    // UPagination's active item is a soft primary button: text-primary on bg-primary/10.
    const primary = resolve('var(--ui-primary)', vars)
    expect(contrast(primary, over(primary, 0.1, sheet(scheme)))).toBeGreaterThanOrEqual(4.5)
  })

  it('draws the unchecked switch track at 3:1 or more on the sheet', () => {
    const track = mainRule('[role="switch"][data-state="unchecked"]', 'background-color')
    expect(track).toBeDefined()
    expect(contrast(resolve(track!, vars), sheet(scheme))).toBeGreaterThanOrEqual(3)
  })

  it('marks the highlighted option and the hovered row with a 3:1 bar', () => {
    for (const sel of ['[data-slot="item"][data-highlighted]', 'tr[data-selectable="true"]:hover > td']) {
      const bar = shadowColor(mainRule(sel, 'box-shadow') ?? '')
      expect(bar, sel).toBeDefined()
      expect(contrast(resolve(bar!, vars), sheet(scheme)), sel).toBeGreaterThanOrEqual(3)
    }
    const tint = mainRule('[data-slot="item"][data-highlighted]', 'background-color')
    expect(tint, 'highlight is full-opacity, not bg-elevated/50').toMatch(/^color-mix|^var/)
  })

  it('sets a zero figure back but keeps it at 3:1 or more on the sheet', () => {
    for (const file of ['LedgerMetric', 'LedgerTally']) {
      const src = read(`layers/shared/components/ledger/${file}.vue`)
      const m = /isZero[^\n]*'text-surface-(\d+) dark:text-surface-(\d+)'/.exec(src)
      expect(m, file).not.toBeNull()
      const step = scheme === 'light' ? m![1] : m![2]
      expect(contrast(resolve(`var(--color-surface-${step})`, vars), sheet(scheme)), file).toBeGreaterThanOrEqual(3)
    }
  })

  it('prints the flash and alert inks at 4.5:1 or more on the desk and a statement tint', () => {
    // 11px small-caps (AppStatusChip labels, LedgerStatement kickers) is small
    // text, so 4.5:1. LedgerStatement lays surface-100/70 (dark: 800/60) on the desk.
    const desk = resolve('var(--ledger-desk)', vars)
    const tint = scheme === 'light'
      ? over(resolve('var(--color-surface-100)', vars), 0.7, desk)
      : over(resolve('var(--color-surface-800)', vars), 0.6, desk)
    for (const ink of ['--ledger-flash-ink', '--ledger-alert-ink']) {
      const c = resolve(`var(${ink})`, vars)
      expect(contrast(c, desk), `${ink} on desk`).toBeGreaterThanOrEqual(4.5)
      expect(contrast(c, tint), `${ink} on tint`).toBeGreaterThanOrEqual(4.5)
      expect(contrast(c, sheet(scheme)), `${ink} on sheet`).toBeGreaterThanOrEqual(4.5)
    }
  })

})

