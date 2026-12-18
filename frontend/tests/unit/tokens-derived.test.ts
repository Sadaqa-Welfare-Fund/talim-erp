import { describe, expect, it } from 'vitest'
import * as tokens from '../../layers/shared/theme/tokens'
import { ledgerVars, resolve, toHex } from '../helpers/ledger-color'

/**
 * tokens.ts carries hex copies of the Ledger colours for code that cannot read
 * a CSS variable (Chart.js, the RatioDial's SVG). They are DERIVED: this pins
 * each one to the value the stylesheets resolve to, so a ramp change in
 * ledger.css / main.css that forgets tokens.ts fails here instead of shipping a
 * chart in the old palette.
 */
const light = ledgerVars('light')
const dark = ledgerVars('dark')
const hex = (expr: string, vars: Map<string, string>) => toHex(resolve(expr, vars))
const STEPS = [0, 50, 100, 200, 300, 400, 500, 600, 700, 800, 900, 950] as const

describe('tokens.ts matches the stylesheets', () => {
  it('surface ramps, light and dark', () => {
    for (const s of STEPS) {
      expect(tokens.surface[s], `light ${s}`).toBe(hex(`var(--color-surface-${s})`, light))
      expect(tokens.surfaceDark[s], `dark ${s}`).toBe(hex(`var(--color-surface-${s})`, dark))
    }
  })

  it('desk, sheet and sidebar roles', () => {
    expect(tokens.body.light).toBe(hex('var(--ledger-desk)', light))
    expect(tokens.body.dark).toBe(hex('var(--ledger-desk)', dark))
    expect(tokens.card.light).toBe(hex('var(--ledger-sheet)', light))
    expect(tokens.card.dark).toBe(hex('var(--ledger-sheet)', dark))
    expect(tokens.sidebar.dark).toBe(hex('var(--color-surface-800)', dark))
  })

  it('semantic colours, light and dark', () => {
    const map = { success: '--ui-success', warning: '--ui-warning', danger: '--ui-error', info: '--ui-info' } as const
    for (const [k, v] of Object.entries(map)) {
      expect(tokens.semantic[k as keyof typeof map], `light ${k}`).toBe(hex(`var(${v})`, light))
      expect(tokens.semanticDark[k as keyof typeof map], `dark ${k}`).toBe(hex(`var(${v})`, dark))
    }
  })

  it('chart categorical hues are the entity dots, in a fixed order', () => {
    const order = ['partner', 'task', 'contact', 'project', 'documents', 'campaign'] as const
    order.forEach((kind, i) => {
      const [, h, l, d] = /^bg-([a-z]+)-(\d+) dark:bg-\1-(\d+)$/.exec(tokens.entityDot[kind])!
      expect(tokens.chartCategorical.light[i], `light ${kind}`).toBe(hex(`var(--color-${h}-${l})`, light))
      expect(tokens.chartCategorical.dark[i], `dark ${kind}`).toBe(hex(`var(--color-${h}-${d})`, dark))
    })
  })
})

describe('one author per Nuxt UI colour', () => {
  // Nuxt UI's colors plugin and ledger-ui.css both declare --ui-color-*, both in
  // @layer theme, and which lands later depends on where the plugin's head
  // <style> goes. Each semantic colour must paint the same either way.
  it.each(['light', 'dark'] as const)('paints the same whichever author wins (%s)', (scheme) => {
    const a = ledgerVars(scheme)
    const b = ledgerVars(scheme, { pluginLast: true })
    for (const c of ['primary', 'success', 'info', 'warning', 'error']) {
      expect(hex(`var(--ui-${c})`, b), c).toBe(hex(`var(--ui-${c})`, a))
    }
  })
})
