export interface HighlightSegment {
  text: string
  match: boolean
}

const MARKS = /\p{M}/gu
const ALNUM = /[\p{L}\p{N}]/u

/** Accent- and case-insensitive form of one string: NFD, combining marks stripped, lowercased. */
function fold(s: string): string {
  return s.normalize('NFD').replace(MARKS, '').toLowerCase()
}

/**
 * True when every letter/digit-bearing token of `q` occurs in `text`, folded
 * the way `highlightSegments` folds (accents and case ignored). For filtering a
 * short client-side list (the palette's tag suggestions) by the typed query.
 */
export function foldedIncludesAll(text: string, q: string): boolean {
  const tokens = fold(q).split(/\s+/).filter((t) => ALNUM.test(t))
  if (tokens.length === 0) return false
  const folded = fold(text)
  return tokens.every((t) => folded.includes(t))
}

/**
 * Splits `text` into plain and matching segments for `q`, the way the backend
 * matches: accent- and case-insensitive, every whitespace-separated token on its
 * own (tokens with no letter or digit are ignored), overlapping and adjacent
 * hits merged. The segments always concatenate back to `text` exactly.
 */
export function highlightSegments(text: string, q: string): HighlightSegment[] {
  if (!text) return []
  const tokens = [...q].map(fold).join('').split(/\s+/).filter((t) => ALNUM.test(t))
  if (tokens.length === 0) return [{ text, match: false }]

  // Folded text with, per folded unit, the original range it came from.
  let folded = ''
  const starts: number[] = []
  const ends: number[] = []
  let i = 0
  for (const ch of text) {
    const f = fold(ch)
    for (let k = 0; k < f.length; k++) {
      starts.push(i)
      ends.push(i + ch.length)
    }
    folded += f
    i += ch.length
  }

  const ranges: [number, number][] = []
  for (const token of tokens) {
    // Short tokens (longest letter/digit run <= 2) match only at a word start, as on the backend.
    const short = Math.max(0, ...(token.match(/[\p{L}\p{N}]+/gu) ?? []).map((r) => r.length)) <= 2
    let at = folded.indexOf(token)
    while (at !== -1) {
      if (short && at > 0 && !/[\s-]/.test(text[starts[at]! - 1]!)) {
        at = folded.indexOf(token, at + 1)
        continue
      }
      let end = ends[at + token.length - 1]!
      // A match swallows the combining marks that trail its last letter.
      while (end < text.length && /^\p{M}$/u.test(text[end]!)) end++
      ranges.push([starts[at]!, end])
      at = folded.indexOf(token, at + 1)
    }
  }
  if (ranges.length === 0) return [{ text, match: false }]

  ranges.sort((a, b) => a[0] - b[0])
  const merged: [number, number][] = []
  for (const r of ranges) {
    const last = merged[merged.length - 1]
    if (last && r[0] <= last[1]) last[1] = Math.max(last[1], r[1])
    else merged.push([r[0], r[1]])
  }

  const out: HighlightSegment[] = []
  let pos = 0
  for (const [s, e] of merged) {
    if (s > pos) out.push({ text: text.slice(pos, s), match: false })
    out.push({ text: text.slice(s, e), match: true })
    pos = e
  }
  if (pos < text.length) out.push({ text: text.slice(pos), match: false })
  return out
}
