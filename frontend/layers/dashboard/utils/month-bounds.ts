/**
 * The half-open instant range `[from, to)` of one LOCAL month: local midnight
 * of the 1st up to local midnight of the next 1st, each as a Z-form ISO string.
 *
 * The server never decides what a "day" is — the client sends instants and
 * buckets the reply by local day. Strings, not `Date`s: ufo JSON-stringifies a
 * `Date` param WITH quotes, and the Z form carries no `+` to decode as a space.
 *
 * @param month 0-based, like `Date#getMonth`. `month + 1 === 12` rolls into
 *   January of the next year, which `Date` handles itself.
 */
export function monthBounds(year: number, month: number): { from: string; to: string } {
  return {
    from: new Date(year, month, 1).toISOString(),
    to: new Date(year, month + 1, 1).toISOString(),
  }
}
