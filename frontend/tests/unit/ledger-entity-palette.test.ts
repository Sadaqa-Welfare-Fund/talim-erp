import { describe, expect, it } from 'vitest'
import { entity, entityDot } from '../../layers/shared/theme/tokens'
import { contrast, hue, ledgerVars, over, resolve, rootDeclarations } from '../helpers/ledger-color'

/**
 * The entity palette (tokens.ts) tags data by module: seven hues that must
 * stay seven, and must never borrow a semantic hue. ledger.css remaps Tailwind's
 * ramps onto five families, which collapsed campaign/task/notes into one plum
 * and turned project into warn and documents into primary; main.css re-authors
 * the entity ramps after it. This reads the CSS the browser reads.
 */
const light = ledgerVars('light')
const dark = ledgerVars('dark')

/** `bg-blue-600 dark:bg-blue-400` → ['blue', '600', '400'] */
function dotSteps(classes: string): [string, string, string] {
  const m = /^bg-([a-z]+)-(\d+) dark:bg-\1-(\d+)$/.exec(classes)
  if (!m) throw new Error(`unexpected entityDot shape: ${classes}`)
  return [m[1]!, m[2]!, m[3]!]
}

const hues = Object.values(entityDot).map(c => dotSteps(c)[0])

/** The last `:root` author of a variable — the value that paints. */
const effective = (name: string) => rootDeclarations(name).at(-1)

describe('entity palette', () => {
  it('names seven distinct Tailwind hues', () => {
    expect(new Set(hues).size).toBe(7)
  })

  it('resolves the seven hues to seven distinct -600 colours', () => {
    const values = hues.map(h => effective(`--color-${h}-600`))
    expect(values.every(Boolean)).toBe(true)
    expect(new Set(values).size).toBe(7)
  })

  it('never lands on the primary, warn, error or info colour', () => {
    const semantic = ['primary', 'amber', 'red', 'sky'].map(h => resolve(`var(--color-${h}-600)`, light))
    for (const h of hues) {
      const c = resolve(`var(--color-${h}-600)`, light)
      for (const s of semantic) {
        // A distinct string can still paint the same colour; compare hue too.
        const d = Math.abs(hue(c) - hue(s))
        expect(Math.min(d, 360 - d), `${h} vs semantic`).toBeGreaterThan(12)
      }
    }
  })

  it('keeps the seven hues at least 15° apart from each other', () => {
    const hs = hues.map(h => hue(resolve(`var(--color-${h}-600)`, light)))
    for (let i = 0; i < hs.length; i++) {
      for (let j = i + 1; j < hs.length; j++) {
        const d = Math.abs(hs[i]! - hs[j]!)
        expect(Math.min(d, 360 - d), `${hues[i]} vs ${hues[j]}`).toBeGreaterThanOrEqual(15)
      }
    }
  })

  it('draws every entity dot at 3:1 or more on the sheet, light and dark', () => {
    const sheetLight = resolve('var(--ledger-sheet)', light)
    const sheetDark = resolve('var(--ledger-sheet)', dark)
    for (const [kind, classes] of Object.entries(entityDot)) {
      const [h, l, d] = dotSteps(classes)
      expect(contrast(resolve(`var(--color-${h}-${l})`, light), sheetLight), `${kind} light`).toBeGreaterThanOrEqual(3)
      expect(contrast(resolve(`var(--color-${h}-${d})`, dark), sheetDark), `${kind} dark`).toBeGreaterThanOrEqual(3)
    }
  })

  it('prints entity chip labels at 4.5:1 or more on their own tint', () => {
    const sheetLight = resolve('var(--ledger-sheet)', light)
    const sheetDark = resolve('var(--ledger-sheet)', dark)
    for (const [kind, classes] of Object.entries(entity)) {
      const m = /^bg-([a-z]+)-50 text-\1-700 dark:bg-\1-950\/40 dark:text-\1-300$/.exec(classes)
      expect(m, kind).not.toBeNull()
      const h = m![1]!
      const bgL = over(resolve(`var(--color-${h}-50)`, light), 1, sheetLight)
      expect(contrast(resolve(`var(--color-${h}-700)`, light), bgL), `${kind} light`).toBeGreaterThanOrEqual(4.5)
      const bgD = over(resolve(`var(--color-${h}-950)`, dark), 0.4, sheetDark)
      expect(contrast(resolve(`var(--color-${h}-300)`, dark), bgD), `${kind} dark`).toBeGreaterThanOrEqual(4.5)
    }
  })
})
