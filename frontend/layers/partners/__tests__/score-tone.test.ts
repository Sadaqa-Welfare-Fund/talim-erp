import { describe, expect, it } from 'vitest'
import { SCORE_MARKER, SCORE_TEXT, scoreTone } from '~~/layers/partners/constants/partner-status'

describe('scoreTone', () => {
  it('bands a score by the integer it rounds to', () => {
    expect(scoreTone(1)).toBe('danger')
    expect(scoreTone(2)).toBe('danger')
    expect(scoreTone(3)).toBe('warn')
    expect(scoreTone(4)).toBe('success')
    expect(scoreTone(5)).toBe('success')
  })

  it('puts a continuous average in the same band as the rating it rounds to', () => {
    // The whole point of rounding rather than a second threshold table: a
    // criterion averaging 3.83 reads as a 4 does, and 2.4 reads as a 2 does.
    expect(scoreTone(3.83)).toBe(scoreTone(4))
    expect(scoreTone(2.4)).toBe(scoreTone(2))
    expect(scoreTone(3.0)).toBe(scoreTone(3))
  })

  it('breaks at the midpoints, and breaks the same way every time', () => {
    // 2.5 and 3.5 are the only two figures where the band could be argued.
    // Whatever they are, both consumers get the same answer — that is the
    // guarantee one table buys and two would not.
    expect(scoreTone(2.5)).toBe('warn')
    expect(scoreTone(3.5)).toBe('success')
    expect(scoreTone(2.49)).toBe('danger')
    expect(scoreTone(3.49)).toBe('warn')
  })

  it('treats an absent score as neutral, never as a low one', () => {
    // Not assessed is not a bad assessment. Colouring it red would publish a
    // judgement nobody made.
    expect(scoreTone(null)).toBe('neutral')
    expect(scoreTone(undefined)).toBe('neutral')
    expect(SCORE_TEXT[scoreTone(null)]).not.toContain('red')
  })

  it('maps every band in both renderings, so neither can fall through', () => {
    for (const s of [1, 2, 3, 4, 5, null]) {
      expect(SCORE_TEXT[scoreTone(s)]).toBeTruthy()
      expect(SCORE_MARKER[scoreTone(s)]).toBeTruthy()
    }
  })
})
