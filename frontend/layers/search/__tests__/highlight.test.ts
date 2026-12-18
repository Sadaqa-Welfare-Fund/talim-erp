import { describe, expect, it } from 'vitest'
import { foldedIncludesAll, highlightSegments } from '../utils/highlight'

const matches = (s: { text: string; match: boolean }[]) => s.filter((x) => x.match).map((x) => x.text)

describe('highlightSegments', () => {
  it('returns one plain segment for an empty query', () => {
    expect(highlightSegments('Hello', '')).toEqual([{ text: 'Hello', match: false }])
    expect(highlightSegments('Hello', '   ')).toEqual([{ text: 'Hello', match: false }])
  })

  it('returns no segments for empty text', () => {
    expect(highlightSegments('', 'a')).toEqual([])
  })

  it('is case-insensitive and keeps the original casing', () => {
    expect(highlightSegments('Clean Water', 'water')).toEqual([
      { text: 'Clean ', match: false },
      { text: 'Water', match: true },
    ])
  })

  it('is accent-insensitive both ways', () => {
    expect(highlightSegments('Água potável', 'agua')).toEqual([
      { text: 'Água', match: true },
      { text: ' potável', match: false },
    ])
    expect(matches(highlightSegments('agua potavel', 'ÁGUA'))).toEqual(['agua'])
  })

  it('handles decomposed input and expanding characters', () => {
    expect(matches(highlightSegments('Café Ña', 'cafe'))).toEqual(['Café'])
    // ß does not decompose; just must not throw or mis-slice
    expect(highlightSegments('Straße', 'stra').map((s) => s.text).join('')).toBe('Straße')
  })

  it('matches multiple tokens', () => {
    const segs = highlightSegments('Borehole rehabilitation, Garissa', 'garissa bore')
    expect(matches(segs)).toEqual(['Bore', 'Garissa'])
    expect(segs.map((s) => s.text).join('')).toBe('Borehole rehabilitation, Garissa')
  })

  it('merges overlapping and adjacent ranges', () => {
    expect(matches(highlightSegments('water', 'wat ater'))).toEqual(['water'])
    expect(matches(highlightSegments('water', 'wat ter'))).toEqual(['water'])
  })

  it('ignores tokens with no letters or digits', () => {
    expect(highlightSegments('a - b', '- ..')).toEqual([{ text: 'a - b', match: false }])
    expect(matches(highlightSegments('a - b', '- a'))).toEqual(['a'])
  })

  it('highlights every occurrence, merging overlaps', () => {
    expect(matches(highlightSegments('ana banana', 'ana'))).toEqual(['ana', 'anana'])
  })

  it('does not treat query characters as regex', () => {
    expect(matches(highlightSegments('a.c abc', 'a.c'))).toEqual(['a.c'])
  })

  it('short tokens (longest alphanumeric run <= 2) match only at a word start', () => {
    expect(matches(highlightSegments('Kenya bank-ke Ake', 'ke'))).toEqual(['Ke', 'ke'])
    expect(matches(highlightSegments('water', 'at'))).toEqual([])
    expect(matches(highlightSegments('water', 'wat'))).toEqual(['wat'])
    expect(matches(highlightSegments('a-b', 'a-b'))).toEqual(['a-b'])
  })

  it('folds the query per character like the text', () => {
    expect(matches(highlightSegments('Água', 'A\u0301gua'))).toEqual(['Água'])
  })
})

describe('foldedIncludesAll', () => {
  it('needs every token, ignoring accents and case', () => {
    expect(foldedIncludesAll('Wäter rights', 'WATER')).toBe(true)
    expect(foldedIncludesAll('Wäter rights', 'water righ')).toBe(true)
    expect(foldedIncludesAll('Wäter rights', 'water law')).toBe(false)
  })

  it('matches nothing for a query with no letter or digit', () => {
    expect(foldedIncludesAll('Water', '  -- ')).toBe(false)
  })
})
