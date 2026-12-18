import { describe, expect, it } from 'vitest'
import { figureParts, isZeroFigure } from '~~/layers/shared/utils/ledgerFigure'

describe('ledgerFigure', () => {
  it('splits a ratio into its figures and passes a plain value through', () => {
    expect(figureParts('48 / 14')).toEqual(['48', '14'])
    expect(figureParts(7)).toEqual(['7'])
  })

  it('treats a value as zero only when every figure is zero', () => {
    expect(isZeroFigure(0)).toBe(true)
    expect(isZeroFigure('0 / 0')).toBe(true)
    // A real reading: must stay at full ink.
    expect(isZeroFigure('48 / 0')).toBe(false)
    expect(isZeroFigure(3)).toBe(false)
  })

  it('treats a formatted zero with a unit as zero', () => {
    // formatBytes prints "0 B"; percentages and money print their own zeros.
    expect(isZeroFigure('0 B')).toBe(true)
    expect(isZeroFigure('0%')).toBe(true)
    expect(isZeroFigure('₺0,00')).toBe(true)
    expect(isZeroFigure('0.0 KB / 0 B')).toBe(true)
    expect(isZeroFigure('10 B')).toBe(false)
    expect(isZeroFigure('0.5 MB')).toBe(false)
    expect(isZeroFigure('—')).toBe(false)
  })
})
