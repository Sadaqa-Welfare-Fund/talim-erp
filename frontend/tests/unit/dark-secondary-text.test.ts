import { readFileSync } from 'node:fs'
import { join } from 'node:path'
import { describe, expect, it } from 'vitest'
import { surfaceDark } from '~~/layers/shared/theme/tokens'

/**
 * In dark mode `surface-400` is sadaqa's secondary text (page subtitles, meta
 * lines, captions — only ever a text colour there). Ledger's #9a9184 read a
 * touch faded on the dark sheet, so talim lifts it toward white and halves its
 * warmth, keeping the same hue: oklch(0.82 0.012 82).
 */
const main = readFileSync(join(__dirname, '..', '..', 'app/assets/css/main.css'), 'utf8')

function lum(hex: string): number {
  const c = [1, 3, 5].map(i => parseInt(hex.slice(i, i + 2), 16) / 255)
    .map(v => (v <= 0.03928 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4))
  return 0.2126 * c[0]! + 0.7152 * c[1]! + 0.0722 * c[2]!
}
const contrast = (a: string, b: string) => {
  const [x, y] = [lum(a), lum(b)].sort((p, q) => q - p)
  return (x! + 0.05) / (y! + 0.05)
}

describe('dark secondary text', () => {
  it('main.css lifts dark surface-400 to #c8c3bc, dark mode only', () => {
    expect(main).toMatch(/:root\.dark\s*\{[^}]*--color-surface-400:\s*#c8c3bc/)
  })

  it('tokens.ts carries the same value', () => {
    expect(surfaceDark[400]).toBe('#c8c3bc')
  })

  it('is lighter than ledger\'s 400 and reads well on the dark sheet', () => {
    expect(lum('#c8c3bc')).toBeGreaterThan(lum('#9a9184'))
    expect(contrast('#c8c3bc', '#1b1917')).toBeGreaterThan(6.5) // ledger's #9a9184: 5.6
  })

  it('lifts dark surface-300 with it so the ramp still climbs 400 < 300 < 200', () => {
    expect(main).toMatch(/:root\.dark\s*\{[^}]*--color-surface-300:\s*#d7d4cd/)
    expect(surfaceDark[300]).toBe('#d7d4cd')
    expect(lum('#d7d4cd')).toBeGreaterThan(lum('#c8c3bc'))
    expect(lum('#d7d4cd')).toBeLessThan(lum(surfaceDark[200]))
  })

  it('lifts dark surface-500 (zero figures, dimmed text) to a middle step, still below 400', () => {
    expect(main).toMatch(/:root\.dark\s*\{[^}]*--color-surface-500:\s*#979188/)
    expect(surfaceDark[500]).toBe('#979188')
    expect(contrast('#979188', '#1b1917')).toBeGreaterThan(5) // ledger's #7b7264: 3.7
    expect(lum('#979188')).toBeLessThan(lum('#c8c3bc'))
  })

  it('lifts input placeholders and input borders a touch in dark, and only those', () => {
    // Nuxt UI's `text-dimmed` (placeholders) and `border-accented` (field edges)
    // are re-pointed on their own, so zero figures (surface-500) and ledger's
    // rules keep their values.
    expect(main).toMatch(/:root\.dark\s*\{[^}]*--ui-text-dimmed:\s*#a39d94/)
    expect(main).toMatch(/:root\.dark\s*\{[^}]*--ui-border-accented:\s*#58534a/)
    expect(contrast('#a39d94', '#1b1917')).toBeGreaterThan(contrast('#979188', '#1b1917'))
    expect(contrast('#58534a', '#1b1917')).toBeGreaterThan(contrast('#4a453d', '#1b1917'))
  })
})
