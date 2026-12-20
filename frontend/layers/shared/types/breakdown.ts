// Copied from sadaqa_erp/frontends/erp-web/layers/shared/types/breakdown.ts @ be50a83a (2026-09-29); sadaqa evolves it independently.
// Only the segment shapes LedgerBreakdown reads are taken; sadaqa's palette
// type (BreakdownTone) belongs to a composable talim does not have.

/**
 * A single row in a proportional breakdown (counts grouped by category,
 * status, location…), with the colour pair a colouring renderer paints it in.
 */
export interface BreakdownSegment {
  key: string
  label: string
  count: number
  bgClass: string
  textClass: string
  /** Deep link to the filtered list this segment represents. */
  to?: string
}

/**
 * A breakdown row for a renderer that assigns no per-row colour.
 *
 * `LedgerBreakdown` ranks by bar length and sort order alone, so a rotating
 * palette there would be decoration with no reading attached. A full
 * `BreakdownSegment` still satisfies this, so a caller that has colours can
 * pass the same list to either renderer.
 */
export type PlainBreakdownSegment = Omit<BreakdownSegment, 'bgClass' | 'textClass'>
